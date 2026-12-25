using System.Collections.Concurrent;
using System.Globalization;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;

internal sealed class AsyncSignal
{
    readonly object gate = new();
    TaskCompletionSource tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);

    internal Task WaitTask
    {
        get { lock (gate) return tcs.Task; }
    }

    internal void Set()
    {
        TaskCompletionSource toComplete;
        lock (gate)
        {
            toComplete = tcs;
            if (toComplete.Task.IsCompleted) return;
        }
        toComplete.TrySetResult();
    }

    internal void Reset()
    {
        lock (gate)
        {
            if (tcs.Task.IsCompleted)
                tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        }
    }
}

internal sealed class App(Stream pipe)
{
    const string ViewId = "replay";
    const string TrayViewId = "tray";
    const string TapNode = "tap";
    const string CaptureNode = "capture";
    const string ActionNode = "save_clip";
    const string HotkeyId = "save_clip";
    const double RescueWindowMs = 90_000.0;
    const long GlobalRamLimitBytes = 192L * 1024 * 1024;
    const int MaxRoutedTracks = 16;
    const int MaxDisplayedClips = 5;
    const int AnimationGuardMs = 240;

    readonly StreamReader input = new(pipe, new UTF8Encoding(false), false, 4096, true);
    readonly StreamWriter output = new(pipe, new UTF8Encoding(false), 4096, true) { AutoFlush = true, NewLine = "\n" };
    readonly AsyncSignal wake = new();
    readonly ConcurrentQueue<Func<Task>> callbacks = new();
    readonly WavPreviewPlayer preview = new();

    // User preferences — out-of-the-box defaults for 95% of users:
    // All PC audio (follows default output, auto-isolates if an app is wired), 30s, Alt+Shift+R, trim silence, OSD on.
    string dataDir = "";
    bool appsOnly;
    string selectedDeviceId = CoreAudio.SystemDefaultRenderId;
    int replaySeconds = 30; // 15 | 30 | 60 | 120 | 300
    string multiTrackMode = "mix"; // mix | separate
    string hotkeyCombo = HotkeyCodec.DefaultCombo;
    string customSaveFolder = "";
    bool mono;
    bool trimSilence = true;
    bool osdNotify = true;
    int retentionLimit; // 0 | 50 | 100
    bool paused;

    // UI & host capability state
    Strings.Lang lang = Strings.Lang.ZhCn;
    bool registered;
    bool suspended = true;
    bool settingsExpanded;
    bool tapSupported;
    bool patchNavSupported;
    bool osdSupported;
    bool hotkeySupported;
    bool traySupported;
    bool navBadgeLive;
    bool hotkeyActive;
    bool hotkeyConflict;
    string hotkeyHintKey = "";
    bool savingBusy;
    long lastManualSaveAt;

    string noticeText = "";
    bool noticeFailed;

    // Native confirm/prompt dialog state
    string? pendingDialogId;
    string? pendingDialogKind; // "rename" | "delete"
    string? pendingDialogClipId;

    // Audio engines & tracks
    readonly ReplayTrack deviceTrack = new("device", "PC Audio", "device", "", 30);
    RingConsumer? tapConsumer;
    string? activeTapStream;
    string activeTapDeviceId = "";
    string activeTapDeviceName = "";
    string currentDefaultDeviceId = "";
    string? pendingTapRequest;
    string pendingTapDeviceId = "";
    string pendingTapDeviceName = "";
    long pendingTapAt;
    int pendingTapOpened;
    long tapRetryAt;
    int tapRetryCount;
    double autoTapResumeAtMs;

    readonly List<ReplayTrack> routedTracks = [];
    readonly Dictionary<string, RingConsumer> routedConsumers = new(StringComparer.Ordinal);
    List<ClipRecord> clips = [];

    DeviceWatcher? deviceWatcher;
    long deviceChangeDueAt;

    // Animation-preserving diff state: keep UiElements alive via ui.patch_state!
    // Defer structural meter_src updates slightly after interactive clicks so 180ms pill/switch animations finish uninterrupted.
    long lastInteractiveAnimAt;
    long meterSyncDueAt;
    string lastSentMeterSrc = "";
    string lastSentHeroTitle = "";
    string lastSentBadge = "";
    bool lastSentBadgeIdle = true;
    double lastSentFill = -1;
    string lastSentPrivacy = "";
    string lastSentSubHint = "";
    bool lastSentNoticeErr;
    string lastTraySaveLabel = "";
    string lastTrayPauseLabel = "";

    string T(string key) => Strings.T(lang, key);
    string F(string key, params object[] args) => string.Format(CultureInfo.InvariantCulture, T(key), args);
    static Dictionary<string, object?> J(params (string Key, object? Value)[] fields) => Wire.Object(fields);

    async Task Send(object frame) => await output.WriteLineAsync(Wire.Encode(frame)).WaitAsync(TimeSpan.FromSeconds(5));

    string EffectiveSaveFolder() =>
        string.IsNullOrWhiteSpace(customSaveFolder) ? WavStorage.DefaultSaveFolder(dataDir) : customSaveFolder;

    void SetNotice(string text, bool failed = false)
    {
        noticeText = text;
        noticeFailed = failed;
    }

    static string SanitizeOsd(string raw)
    {
        var sb = new StringBuilder(Math.Min(raw.Length, 96));
        foreach (char c in raw)
        {
            if (char.IsControl(c) || CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.Format) continue;
            if (sb.Length >= 96) break;
            sb.Append(c);
        }
        string clean = sb.ToString().Trim();
        if (clean.Length > 0 && char.IsHighSurrogate(clean[^1])) clean = clean[..^1];
        return clean.Length > 0 ? clean : "OK";
    }

    async Task SendOsd(string text)
    {
        if (!osdSupported || string.IsNullOrWhiteSpace(text)) return;
        await Send(J(("type", "osd.show"), ("id", "osd_" + Guid.NewGuid().ToString("N")), ("text", SanitizeOsd(text))));
    }

    void RefreshDefaultDeviceCache()
    {
        var def = CoreAudio.GetDefaultRender();
        Volatile.Write(ref currentDefaultDeviceId, def?.Id ?? "");
    }

    void LoadSettings()
    {
        try
        {
            if (dataDir.Length == 0) return;
            string p = Path.Combine(dataDir, "settings.json");
            if (!File.Exists(p) || new FileInfo(p).Length > 32768) return;
            using var doc = JsonDocument.Parse(File.ReadAllText(p));
            var r = doc.RootElement;
            if (r.TryGetProperty("appsOnly", out var ao) && ao.ValueKind is JsonValueKind.True or JsonValueKind.False)
                appsOnly = ao.GetBoolean();
            else if (r.TryGetProperty("routedOnly", out var ro) && ro.ValueKind is JsonValueKind.True or JsonValueKind.False)
                appsOnly = ro.GetBoolean();
            else
                appsOnly = Wire.Str(r, "sourceMode", "auto") == "routed";

            string dev = Wire.Str(r, "deviceId", CoreAudio.SystemDefaultRenderId);
            selectedDeviceId = string.IsNullOrWhiteSpace(dev) ? CoreAudio.SystemDefaultRenderId : dev;

            int sec = Wire.IntVal(r, "replaySeconds", Wire.IntVal(r, "windowSeconds", 30));
            replaySeconds = sec is 15 or 30 or 60 or 120 or 300 ? sec : 30;

            string multi = Wire.Str(r, "multiTrackMode", "mix");
            multiTrackMode = multi is "mix" or "separate" ? multi : "mix";

            if (r.TryGetProperty("hotkey", out var hkEl) && hkEl.ValueKind == JsonValueKind.String)
            {
                string rawHk = hkEl.GetString() ?? "";
                hotkeyCombo = rawHk.Length == 0 ? "" : (HotkeyCodec.TryParse(rawHk, out _, out _, out string norm) ? norm : HotkeyCodec.DefaultCombo);
            }
            customSaveFolder = Wire.Str(r, "saveFolder", "");
            mono = Wire.BoolVal(r, "mono", false);
            trimSilence = Wire.BoolVal(r, "trimSilence", true);
            osdNotify = Wire.BoolVal(r, "osdNotify", true);
            int ret = Wire.IntVal(r, "retention", 0);
            retentionLimit = ret is 0 or 50 or 100 ? ret : 0;
            paused = Wire.BoolVal(r, "paused", false);
        }
        catch { }
        deviceTrack.SetWindowSeconds(replaySeconds);
    }

    void SaveSettings()
    {
        try
        {
            if (dataDir.Length == 0) return;
            string p = Path.Combine(dataDir, "settings.json");
            string json = Wire.Encode(J(
                ("appsOnly", appsOnly),
                ("deviceId", selectedDeviceId),
                ("replaySeconds", replaySeconds),
                ("multiTrackMode", multiTrackMode),
                ("hotkey", hotkeyCombo),
                ("saveFolder", customSaveFolder),
                ("mono", mono),
                ("trimSilence", trimSilence),
                ("osdNotify", osdNotify),
                ("retention", retentionLimit),
                ("paused", paused)));
            File.WriteAllText(p + ".tmp", json);
            File.Move(p + ".tmp", p, true);
        }
        catch { }
    }

    bool HasLiveRoutedTracks() => routedTracks.Any(t => !t.IsClosed);

    bool ShouldTapDevice(double nowMs)
    {
        if (paused || !tapSupported || appsOnly) return false;
        return !HasLiveRoutedTracks() && nowMs >= autoTapResumeAtMs;
    }

    bool IsFollowingDefault() =>
        string.IsNullOrWhiteSpace(selectedDeviceId) ||
        string.Equals(selectedDeviceId, CoreAudio.SystemDefaultRenderId, StringComparison.OrdinalIgnoreCase);

    (string Id, string Name)? ResolveTargetDevice()
    {
        var def = CoreAudio.GetDefaultRender();
        Volatile.Write(ref currentDefaultDeviceId, def?.Id ?? "");
        if (IsFollowingDefault()) return def;
        var (active, name) = CoreAudio.Describe(selectedDeviceId);
        return active ? (selectedDeviceId, string.IsNullOrWhiteSpace(name) ? selectedDeviceId : name) : null;
    }

    void StopActiveTapOnly()
    {
        var c = tapConsumer;
        tapConsumer = null;
        activeTapStream = null;
        activeTapDeviceId = "";
        c?.Dispose();
    }

    void StopTapLocal()
    {
        StopActiveTapOnly();
        pendingTapRequest = null;
        pendingTapDeviceId = "";
        pendingTapDeviceName = "";
        pendingTapOpened = 0;
    }

    async Task DetachTapAsync()
    {
        bool hadHostTap = activeTapStream != null || pendingTapRequest != null;
        StopTapLocal();
        if (hadHostTap)
            await Send(J(("type", "audio.tap"), ("id", "stop_" + Guid.NewGuid().ToString("N")), ("node", TapNode)));
    }

    async Task ReconcileTapAsync(bool forceReconnect = false)
    {
        double nowMs = MonoClock.NowMs;
        if (!ShouldTapDevice(nowMs))
        {
            if (activeTapStream != null || pendingTapRequest != null)
                await DetachTapAsync();
            return;
        }

        var target = ResolveTargetDevice();
        if (target is null)
        {
            if (activeTapStream != null || pendingTapRequest != null)
                await DetachTapAsync();
            return;
        }

        var (concreteId, friendlyName) = target.Value;
        deviceTrack.Label = friendlyName;

        if (!forceReconnect && activeTapStream != null && pendingTapRequest == null &&
            string.Equals(activeTapDeviceId, concreteId, StringComparison.OrdinalIgnoreCase))
        {
            activeTapDeviceName = friendlyName;
            return;
        }
        if (!forceReconnect && pendingTapRequest != null &&
            string.Equals(pendingTapDeviceId, concreteId, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        pendingTapRequest = "tap_" + Guid.NewGuid().ToString("N");
        pendingTapDeviceId = concreteId;
        pendingTapDeviceName = friendlyName;
        pendingTapAt = Environment.TickCount64;
        pendingTapOpened = 0;
        await Send(J(
            ("type", "audio.tap"),
            ("id", pendingTapRequest),
            ("node", TapNode),
            ("value", "device:" + concreteId),
            ("ui", J(("background", true)))));
    }

    async Task SyncHotkeyAsync()
    {
        if (!hotkeySupported) return;
        hotkeyActive = false;
        hotkeyConflict = false;
        if (string.IsNullOrWhiteSpace(hotkeyCombo))
        {
            await Send(J(("type", "hotkeys.register"), ("id", HotkeyId), ("ui", J(("vk", 0), ("modifiers", 0)))));
            return;
        }
        if (!HotkeyCodec.TryParse(hotkeyCombo, out int vk, out int mods, out string norm))
        {
            hotkeyHintKey = "hotkey.need_mod";
            return;
        }
        hotkeyCombo = norm;
        hotkeyHintKey = "";
        await Send(J(("type", "hotkeys.register"), ("id", HotkeyId), ("ui", J(("vk", vk), ("modifiers", mods)))));
    }

    async Task SyncRoutedFlowAsync()
    {
        string value = paused ? "pause" : "resume";
        foreach (string streamId in routedConsumers.Keys.ToArray())
            await Send(J(("type", "flow"), ("stream", streamId), ("value", value)));
    }

    bool PruneTracksAndEnforceLimits(double nowMs)
    {
        deviceTrack.Prune(nowMs);
        bool removedAny = false;
        for (int i = routedTracks.Count - 1; i >= 0; i--)
        {
            var tr = routedTracks[i];
            if (tr.IsClosed && nowMs - tr.ClosedAtMs > RescueWindowMs)
            {
                tr.Clear();
                routedTracks.RemoveAt(i);
                removedAny = true;
            }
            else if (!tr.IsClosed)
            {
                tr.Prune(nowMs);
            }
        }

        long totalRam = TotalRamBytes();
        while (totalRam > GlobalRamLimitBytes)
        {
            var victim = routedTracks.Where(t => t.IsClosed).OrderBy(t => t.ClosedAtMs).FirstOrDefault();
            if (victim == null) break;
            victim.Clear();
            routedTracks.Remove(victim);
            removedAny = true;
            totalRam = TotalRamBytes();
        }
        return removedAny;
    }

    long TotalRamBytes()
    {
        long sum = deviceTrack.MemoryBytes;
        for (int i = 0; i < routedTracks.Count; i++) sum += routedTracks[i].MemoryBytes;
        return sum;
    }

    // Strictly validated against host PluginCapture.Key rules: only "" | "device:<id>" | "app:<positivePid>".
    string ComputeMeterSource()
    {
        if (paused || !tapSupported) return "";
        if (HasLiveRoutedTracks())
        {
            foreach (var tr in routedTracks)
            {
                if (!tr.IsClosed && tr.Key.StartsWith("app:", StringComparison.Ordinal) &&
                    int.TryParse(tr.Key.AsSpan(4), NumberStyles.Integer, CultureInfo.InvariantCulture, out int pid) && pid > 0)
                    return "app:" + pid.ToString(CultureInfo.InvariantCulture);
            }
            return "";
        }
        if (!appsOnly && activeTapStream != null && activeTapDeviceId.Length > 0 && !activeTapDeviceId.Any(char.IsControl))
            return "device:" + activeTapDeviceId;
        return "";
    }

    (TrackStats Stats, string HeroTitle, string BadgeText, bool BadgeIdle, bool IsLive) ComputeOverview(double nowMs)
    {
        bool liveRouted = HasLiveRoutedTracks();
        bool useRouted = appsOnly || liveRouted;

        if (paused)
        {
            var stats = AggregateOverviewStats(useRouted, nowMs);
            return (stats, T("hero.paused"), T("badge.paused"), true, false);
        }

        if (useRouted)
        {
            var stats = AggregateOverviewStats(true, nowMs);
            var activeNames = routedTracks.Where(t => !t.IsClosed).Select(t => t.Label).Distinct().ToArray();
            if (activeNames.Length == 0)
                return (stats, T("hero.wait_app"), T("badge.silent"), true, false);
            string names = activeNames.Length <= 2
                ? string.Join(" + ", activeNames)
                : string.Join(" + ", activeNames.Take(2)) + $" +{activeNames.Length - 2}";
            string badge = stats.HasAudio ? F("badge.recorded_fmt", Math.Max(1.0, Math.Round(stats.AudibleSeconds))) : T("badge.silent");
            return (stats, F("hero.routed_fmt", names), badge, !stats.HasAudio, true);
        }

        var devStats = deviceTrack.GetStats(nowMs);
        if (!tapSupported)
            return (devStats, T("hero.unsupported"), T("badge.paused"), true, false);
        if (pendingTapRequest != null && activeTapStream == null)
            return (devStats, T("hero.connecting"), T("badge.silent"), true, false);
        if (activeTapStream == null)
            return (devStats, T("hero.no_device"), T("badge.silent"), true, false);

        string devName = activeTapDeviceName.Length > 0 ? activeTapDeviceName : T("device.sys_label");
        string devBadge = devStats.HasAudio ? F("badge.recorded_fmt", Math.Max(1.0, Math.Round(devStats.AudibleSeconds))) : T("badge.silent");
        return (devStats, F("hero.device_fmt", devName), devBadge, !devStats.HasAudio, true);
    }

    TrackStats AggregateOverviewStats(bool routed, double nowMs)
    {
        if (!routed) return deviceTrack.GetStats(nowMs);
        double maxTimeline = 0, maxAudible = 0;
        float maxPeak = 0;
        long totalRam = 0, totalDrops = 0;
        bool hasAudio = false;
        var list = routedTracks.Any(t => !t.IsClosed) ? routedTracks.Where(t => !t.IsClosed) : routedTracks;
        foreach (var tr in list)
        {
            var s = tr.GetStats(nowMs);
            if (s.TimelineSeconds > maxTimeline) maxTimeline = s.TimelineSeconds;
            if (s.AudibleSeconds > maxAudible) maxAudible = s.AudibleSeconds;
            if (s.Peak > maxPeak) maxPeak = s.Peak;
            totalRam += s.MemoryBytes;
            totalDrops += s.HostDrops;
            hasAudio |= s.HasAudio;
        }
        return new TrackStats(maxTimeline, maxAudible, totalRam, maxPeak, totalDrops, hasAudio);
    }

    static object NativeCard(List<(object Node, int Height)> rows, int padding = 16, int gap = 10)
    {
        int totalH = padding * 2;
        var children = new List<object>(rows.Count);
        for (int i = 0; i < rows.Count; i++)
        {
            if (i > 0) totalH += gap;
            totalH += rows[i].Height;
            children.Add(rows[i].Node);
        }
        return J(("type", "card"), ("height", totalH), ("padding", padding), ("gap", gap), ("children", children));
    }

    string SaveButtonLabel()
    {
        if (savingBusy) return T("btn.saving");
        string core = replaySeconds >= 60 && replaySeconds % 60 == 0
            ? F("btn.save_min", replaySeconds / 60)
            : F("btn.save_sec", replaySeconds);
        if (hotkeyActive && hotkeyCombo.Length > 0) return $"{core}  ·  {hotkeyCombo}";
        return core;
    }

    string TraySaveLabel() =>
        replaySeconds >= 60 && replaySeconds % 60 == 0
            ? F("tray.save_min", replaySeconds / 60)
            : F("tray.save_sec", replaySeconds);

    string DurationLabel(int sec) => sec switch
    {
        15 => T("dur.15"),
        60 => T("dur.60"),
        120 => T("dur.120"),
        300 => T("dur.300"),
        _ => T("dur.30")
    };

    int ParseDuration(string val)
    {
        if (val == T("dur.15") || val == "15s") return 15;
        if (val == T("dur.60") || val == "60s") return 60;
        if (val == T("dur.120") || val is "2m" or "120s") return 120;
        if (val == T("dur.300") || val is "5m" or "300s") return 300;
        return 30;
    }

    (string Text, bool IsError) ComputeSubHint()
    {
        if (noticeText.Length > 0) return (noticeText, noticeFailed);
        if (hotkeyConflict && hotkeyCombo.Length > 0) return (F("hint.hk_conflict", hotkeyCombo), true);
        if (hotkeyActive && hotkeyCombo.Length > 0) return (F("hint.ready_hk", hotkeyCombo), false);
        return (T("hint.ready_nohk"), false);
    }

    (string Text, bool IsError) ComputeHotkeyHint()
    {
        if (hotkeyHintKey.Length > 0) return (T(hotkeyHintKey), true);
        if (hotkeyConflict && hotkeyCombo.Length > 0) return (T("hotkey.conflict"), true);
        return (T("hotkey.tip"), false);
    }

    string EmptyClipsHint() =>
        hotkeyActive && hotkeyCombo.Length > 0 ? F("clips.empty_hk", hotkeyCombo) : T("clips.empty_nohk");

    string FormatClipDisplayTitle(ClipRecord c)
    {
        string stem = Path.GetFileNameWithoutExtension(c.FileName);
        if (!stem.StartsWith("Replay_", StringComparison.OrdinalIgnoreCase)) return stem;
        string timeText = DateTimeOffset.FromUnixTimeMilliseconds(c.CreatedUnixMs).ToLocalTime().ToString("HH:mm", CultureInfo.InvariantCulture);
        string src = string.IsNullOrWhiteSpace(c.SourceLabel) ? T("device.sys_label") : c.SourceLabel;
        return $"{timeText} · {src}";
    }

    string MultiLabel(string mode) => mode == "separate" ? T("multi.separate") : T("multi.mix");
    string RetentionLabel() => retentionLimit switch { 50 => T("ret.50"), 100 => T("ret.100"), _ => T("ret.off") };

    Dictionary<string, object?> BuildStateMap(double nowMs, bool includeMeter)
    {
        var (stats, heroTitle, badgeText, badgeIdle, _) = ComputeOverview(nowMs);
        double fillPct = Math.Clamp(Math.Round(stats.AudibleSeconds / replaySeconds * 100.0, 1), 0, 100);
        string privacyText = F("privacy.fmt", WavStorage.FormatBytes(TotalRamBytes()));
        var (subHint, subErr) = ComputeSubHint();
        var (hkHint, hkErr) = ComputeHotkeyHint();

        lastSentHeroTitle = heroTitle;
        lastSentBadge = badgeText;
        lastSentBadgeIdle = badgeIdle;
        lastSentFill = fillPct;
        lastSentPrivacy = privacyText;
        lastSentSubHint = subHint;
        lastSentNoticeErr = subErr;

        var map = J(
            ("recording_on", !paused),
            ("hero_title", heroTitle),
            ("recorded_badge", badgeText),
            ("badge_idle", badgeIdle),
            ("fill_pct", fillPct),
            ("save_btn", SaveButtonLabel()),
            ("save_busy", savingBusy),
            ("sub_hint", subHint),
            ("notice_is_err", subErr),
            ("replay_sec", DurationLabel(replaySeconds)),
            ("capture_mode", appsOnly ? T("mode.apps") : T("mode.pc")),
            ("apps_only", appsOnly),
            ("device_id", selectedDeviceId),
            ("mode_tip", appsOnly ? T("tip.mode_apps") : T("tip.mode_pc")),
            ("multi_mode", MultiLabel(multiTrackMode)),
            ("empty_clips_hint", EmptyClipsHint()),
            ("settings_open", settingsExpanded),
            ("hotkey_display", hotkeyCombo.Length > 0 ? hotkeyCombo : T("hotkey.unbound")),
            ("hotkey_empty", hotkeyCombo.Length == 0),
            ("hotkey_err", hkErr),
            ("hotkey_hint", hkHint),
            ("save_folder", EffectiveSaveFolder()),
            ("folder_is_default", customSaveFolder.Length == 0),
            ("trim_silence", trimSilence),
            ("osd_notify", osdNotify),
            ("wav_format", mono ? T("format.mono") : T("format.stereo")),
            ("retention", RetentionLabel()),
            ("privacy_text", privacyText));

        if (includeMeter)
        {
            string m = ComputeMeterSource();
            lastSentMeterSrc = m;
            map["meter_src"] = m;
        }
        return map;
    }

    object PageHeader() =>
        J(("type", "row"), ("height", 50), ("gap", 12), ("align", "center"), ("children", new object[]
        {
            J(("type", "column"), ("weight", 1), ("height", 50), ("gap", 3), ("children", new object[]
            {
                J(("type", "text"), ("text", T("title")), ("height", 30),
                    ("style", J(("fontSize", 22), ("fontWeight", 600)))),
                J(("type", "text"), ("text", T("subtitle")), ("height", 17),
                    ("style", J(("fontSize", 12), ("color", "@text.secondary"))))
            })),
            // Native SonicRoute toggle (omit style -> UiPrimitives.DrawSwitch with smooth 120ms thumb glide!)
            J(("type", "toggle"), ("id", "recording_toggle"), ("text", T("toggle.recording")),
                ("$bind", "recording_on"), ("onChange", "recording_toggle"), ("width", 118), ("height", 32))
        }));

    object MainCard(double nowMs)
    {
        string[] durOpts = [T("dur.15"), T("dur.30"), T("dur.60"), T("dur.120"), T("dur.300")];
        string[] modeOpts = [T("mode.pc"), T("mode.apps")];
        var tabsStyle = J(("transition", 180), ("fontSize", 12));

        var rows = new List<(object, int)>
        {
            // 1. SonicRoute native section header (20px @accent icon + 14.5pt SemiBold) + animated status badge
            (J(("type", "row"), ("height", 26), ("gap", 10), ("align", "center"), ("children", new object[]
            {
                J(("type", "section_header"), ("id", "hero_header"), ("icon", "History"), ("$bind", "hero_title"),
                    ("weight", 1), ("height", 26)),
                J(("type", "badge"), ("id", "recorded_badge"), ("$bind", "recorded_badge"), ("selected", "badge_idle"),
                    ("width", 90), ("height", 22),
                    ("style", J(
                        ("fontSize", 11),
                        ("radius", 11),
                        ("color", "@accent"),
                        ("background", "@nav.selected"),
                        ("selected", J(("background", "@surface.alt"))),
                        ("transition", 180))))
            })), 26),

            // 2. Live 60-144 FPS spectrum strip + smooth 220ms buffer progress bar (shares audio.tap stream, 0% CPU when hidden/paused)
            (J(("type", "column"), ("height", 60), ("padding", 8), ("gap", 6),
                ("style", J(("background", "@surface.alt"), ("border", "@border"), ("stroke", 1), ("radius", 8))),
                ("children", new object[]
                {
                    J(("type", "spectrum"), ("id", "live_spectrum"), ("source", "$meter_src"),
                        ("bands", 32), ("scale", "log"), ("height", 32),
                        ("style", J(("accent", "@accent")))),
                    J(("type", "progress"), ("id", "fill_bar"), ("$bind", "fill_pct"), ("min", 0), ("max", 100),
                        ("height", 6), ("style", J(("accent", "@accent"), ("transition", 220))))
                })), 60),

            // 3. Big one-click primary Save button (full width, tactile accent hover/press)
            (J(("type", "accent_button"), ("id", "save_primary"), ("icon", "History"),
                ("$bind", "save_btn"), ("disabled", "save_busy"), ("onClick", "save_primary"),
                ("height", 40), ("style", J(("fontSize", 13.5), ("radius", 8)))), 40),

            // 4. Calm 1-line feedback / hotkey tip (in-place patch_state, zero layout jump, smooth error tint)
            (J(("type", "text"), ("id", "sub_hint"), ("$bind", "sub_hint"), ("selected", "notice_is_err"),
                ("height", 18),
                ("style", J(
                    ("fontSize", 12),
                    ("color", "@text.secondary"),
                    ("selected", J(("color", "@fail"))),
                    ("transition", 180)))), 18),

            (J(("type", "divider"), ("height", 1)), 1),

            // 5. Duration tabs — native UiSegmentedSwitch with 180ms sliding pill animation!
            (J(("type", "row"), ("height", 30), ("gap", 10), ("align", "center"), ("children", new object[]
            {
                J(("type", "text"), ("text", T("label.duration")), ("width", 64), ("height", 30),
                    ("style", J(("fontSize", 12.5), ("color", "@text.secondary")))),
                J(("type", "tabs"), ("id", "replay_sec"), ("weight", 1), ("height", 30),
                    ("$bind", "replay_sec"), ("options", durOpts), ("onChange", "replay_sec"), ("style", tabsStyle))
            })), 30),

            // 6. Capture mode tabs — native UiSegmentedSwitch with 180ms sliding pill animation!
            (J(("type", "row"), ("height", 30), ("gap", 10), ("align", "center"), ("children", new object[]
            {
                J(("type", "text"), ("text", T("label.mode")), ("width", 64), ("height", 30),
                    ("style", J(("fontSize", 12.5), ("color", "@text.secondary")))),
                J(("type", "tabs"), ("id", "capture_mode"), ("weight", 1), ("height", 30),
                    ("$bind", "capture_mode"), ("options", modeOpts), ("onChange", "capture_mode"), ("style", tabsStyle))
            })), 30),

            // 7. Always-visible source row (no layout jump when switching modes; smooth opacity/highlight transition!)
            (J(("type", "row"), ("height", 32), ("gap", 8), ("align", "center"), ("children", new object[]
            {
                J(("type", "text"), ("text", T("label.device")), ("width", 64), ("height", 32),
                    ("style", J(("fontSize", 12.5), ("color", "@text.secondary")))),
                // Native device_picker (omit style & text -> host native ComboBox + localized alias resolution)
                J(("type", "device_picker"), ("id", "device_pick"), ("flow", "render"),
                    ("includeDefault", true), ("weight", 1), ("height", 32),
                    ("$bind", "device_id"), ("disabled", "apps_only"), ("onChange", "device_pick")),
                J(("type", "secondary_button"), ("id", "goto_apps"), ("icon", "Apps"),
                    ("text", T("btn.goto_apps")), ("openPage", "host:apps"), ("selected", "apps_only"),
                    ("width", 148), ("height", 32), ("style", J(("fontSize", 12), ("radius", 6))))
            })), 32),

            // 8. Calm 1-line mode explanation
            (J(("type", "text"), ("id", "mode_tip"), ("$bind", "mode_tip"), ("height", 18),
                ("style", J(("fontSize", 11.5), ("color", "@text.secondary")))), 18)
        };

        // Routed apps section (only shown when user has routed app streams connected or in 90s rescue window)
        if (routedTracks.Count > 0)
        {
            rows.Add((J(("type", "divider"), ("height", 1)), 1));
            int shown = Math.Min(routedTracks.Count, 4);
            for (int i = 0; i < shown; i++)
            {
                var tr = routedTracks[i];
                var ts = tr.GetStats(nowMs);
                string label = tr.IsClosed
                    ? F("routed.rescue_fmt", tr.Label, Math.Max(1, (int)Math.Ceiling((RescueWindowMs - (nowMs - tr.ClosedAtMs)) / 1000.0)))
                    : F("routed.live_fmt", tr.Label, Math.Round(ts.AudibleSeconds));
                rows.Add((J(("type", "row"), ("height", 28), ("gap", 8), ("align", "center"), ("children", new object[]
                {
                    J(("type", "icon"), ("icon", "Apps"), ("width", 14), ("height", 14),
                        ("style", J(("color", tr.IsClosed ? "@text.secondary" : "@accent")))),
                    J(("type", "text"), ("text", label), ("weight", 1), ("height", 28),
                        ("style", J(("fontSize", 12.5), ("color", tr.IsClosed ? "@text.secondary" : "@text.primary")))),
                    J(("type", "secondary_button"), ("id", $"save_track_{i}"),
                        ("text", tr.IsClosed ? T("routed.rescue") : T("routed.save")),
                        ("onClick", $"save_track_{i}"), ("width", 78), ("height", 26),
                        ("disabled", savingBusy || !ts.HasAudio), ("style", J(("fontSize", 12), ("radius", 6))))
                })), 28));
            }

            if (routedTracks.Count >= 2)
            {
                string[] multiOpts = [T("multi.mix"), T("multi.separate")];
                rows.Add((J(("type", "row"), ("height", 28), ("gap", 10), ("align", "center"), ("children", new object[]
                {
                    J(("type", "text"), ("text", T("multi.label")), ("width", 64), ("height", 28),
                        ("style", J(("fontSize", 12), ("color", "@text.secondary")))),
                    J(("type", "tabs"), ("id", "multi_mode"), ("weight", 1), ("height", 28),
                        ("$bind", "multi_mode"), ("options", multiOpts), ("onChange", "multi_mode"), ("style", tabsStyle))
                })), 28));
            }
        }

        return NativeCard(rows);
    }

    object ClipsCard()
    {
        string? playingId = preview.PlayingClipId;
        string headerTitle = clips.Count > 0 ? $"{T("clips.title")} ({clips.Count})" : T("clips.title");
        var rows = new List<(object, int)>
        {
            (J(("type", "row"), ("height", 28), ("gap", 8), ("align", "center"), ("children", new object[]
            {
                J(("type", "section_header"), ("icon", "File"), ("text", headerTitle), ("weight", 1), ("height", 28)),
                J(("type", "secondary_button"), ("id", "open_folder"), ("text", T("clips.open_folder")),
                    ("onClick", "open_folder"), ("width", 96), ("height", 28), ("style", J(("fontSize", 12), ("radius", 6))))
            })), 28)
        };

        if (clips.Count == 0)
        {
            rows.Add((J(("type", "text"), ("id", "empty_clips_hint"), ("$bind", "empty_clips_hint"), ("height", 20),
                ("style", J(("fontSize", 12), ("color", "@text.secondary")))), 20));
            return NativeCard(rows);
        }

        int count = Math.Min(clips.Count, MaxDisplayedClips);
        for (int i = 0; i < count; i++)
        {
            var c = clips[i];
            bool isPlaying = string.Equals(playingId, c.Id, StringComparison.Ordinal);
            string title = FormatClipDisplayTitle(c);
            string meta = c.Mono
                ? $"{c.DurationSec:F1}s · {WavStorage.FormatBytes(c.SizeBytes)} · {T("clips.mono_tag")}"
                : $"{c.DurationSec:F1}s · {WavStorage.FormatBytes(c.SizeBytes)}";

            rows.Add((J(("type", "row"), ("height", 38), ("gap", 6), ("align", "center"), ("children", new object[]
            {
                J(("type", "icon_button"), ("id", $"clip_play_{i}"), ("icon", isPlaying ? "Pause" : "Play"),
                    ("text", isPlaying ? T("clips.stop_tip") : T("clips.play_tip")),
                    ("tooltip", isPlaying ? T("clips.stop_tip") : T("clips.play_tip")),
                    ("selected", isPlaying), ("onClick", $"clip_play_{i}"), ("width", 30), ("height", 30)),
                J(("type", "column"), ("weight", 1), ("height", 38), ("gap", 2), ("children", new object[]
                {
                    J(("type", "text"), ("text", title), ("height", 19), ("style", J(("fontSize", 13), ("fontWeight", 500)))),
                    J(("type", "text"), ("text", meta), ("height", 16), ("tabular-nums", true),
                        ("style", J(("fontSize", 11.5), ("color", "@text.secondary"))))
                })),
                J(("type", "secondary_button"), ("id", $"clip_reveal_{i}"), ("text", T("clips.locate")),
                    ("onClick", $"clip_reveal_{i}"), ("width", 74), ("height", 28), ("style", J(("fontSize", 12), ("radius", 6)))),
                J(("type", "icon_button"), ("id", $"clip_rename_{i}"), ("icon", "Edit"),
                    ("text", T("clips.rename_tip")), ("tooltip", T("clips.rename_tip")),
                    ("onClick", $"clip_rename_{i}"), ("width", 28), ("height", 28)),
                J(("type", "icon_button"), ("id", $"clip_del_{i}"), ("icon", "Delete"),
                    ("text", T("clips.delete_tip")), ("tooltip", T("clips.delete_tip")),
                    ("onClick", $"clip_del_{i}"), ("width", 28), ("height", 28))
            })), 38));
        }
        return NativeCard(rows);
    }

    object SettingsPanel()
    {
        string[] fmtOpts = [T("format.stereo"), T("format.mono")];
        string[] retOpts = [T("ret.off"), T("ret.50"), T("ret.100")];
        var tabsStyle = J(("transition", 180), ("fontSize", 12));
        var switchStyle = J(("transition", 150));

        // Matches SonicRoute HotkeyBinding.Draw pill styling (radius 8, @surface.bg, @border, @accent SemiBold)
        var hotkeyStyle = J(
            ("background", "@surface.bg"),
            ("border", "@border"),
            ("stroke", 1),
            ("radius", 8),
            ("color", "@accent"),
            ("fontSize", 12.5),
            ("fontWeight", 600),
            ("transition", 150),
            ("hover", J(("background", "@nav.hover"), ("border", "@accent"))),
            ("selected", J(("border", "@fail"), ("color", "@fail"))));

        var items = new List<object>
        {
            J(("type", "row"), ("height", 34), ("gap", 8), ("align", "center"), ("children", new object[]
            {
                J(("type", "icon"), ("icon", "Keyboard"), ("width", 16), ("height", 16),
                    ("style", J(("color", "@text.secondary")))),
                J(("type", "text"), ("text", T("label.hotkey")), ("width", 64), ("height", 34),
                    ("style", J(("fontSize", 12.5), ("color", "@text.secondary")))),
                J(("type", "hotkey_recorder"), ("id", "hotkey_bind"), ("weight", 1), ("height", 32),
                    ("align", "center"), ("$bind", "hotkey_display"), ("selected", "hotkey_err"),
                    ("onChange", "hotkey_bind"), ("style", hotkeyStyle)),
                J(("type", "icon_button"), ("id", "hotkey_clear"), ("icon", "Close"),
                    ("text", T("tip.hotkey_clear")), ("tooltip", T("tip.hotkey_clear")),
                    ("disabled", "hotkey_empty"), ("onClick", "hotkey_clear"), ("width", 32), ("height", 32))
            })),
            J(("type", "text"), ("id", "hotkey_hint"), ("$bind", "hotkey_hint"), ("selected", "hotkey_err"),
                ("height", 18),
                ("style", J(
                    ("fontSize", 11.5),
                    ("color", "@text.secondary"),
                    ("selected", J(("color", "@fail"))),
                    ("transition", 150)))),
            J(("type", "row"), ("height", 34), ("gap", 8), ("align", "center"), ("children", new object[]
            {
                J(("type", "icon"), ("icon", "File"), ("width", 16), ("height", 16),
                    ("style", J(("color", "@text.secondary")))),
                J(("type", "text"), ("text", T("label.folder")), ("width", 64), ("height", 34),
                    ("style", J(("fontSize", 12.5), ("color", "@text.secondary")))),
                J(("type", "folder_picker"), ("id", "save_folder"), ("weight", 1), ("height", 32),
                    ("$bind", "save_folder"), ("onChange", "save_folder")),
                J(("type", "secondary_button"), ("id", "folder_reset"), ("text", T("btn.reset_folder")),
                    ("disabled", "folder_is_default"), ("onClick", "folder_reset"),
                    ("width", 76), ("height", 32), ("style", J(("fontSize", 12), ("radius", 6))))
            })),
            J(("type", "divider"), ("height", 1)),
            // Native SonicRoute settings_switch rows (exact match to SettingsPageView with icon, title, hint, divider & 150ms switch glide!)
            J(("type", "settings_switch"), ("id", "trim_silence"), ("icon", "Filter"),
                ("text", T("opt.trim")), ("hint", T("opt.trim_hint")), ("divider", true),
                ("height", 48), ("$bind", "trim_silence"), ("onChange", "trim_silence"), ("style", switchStyle)),
            J(("type", "settings_switch"), ("id", "osd_notify"), ("icon", "Message"),
                ("text", T("opt.osd")), ("hint", T("opt.osd_hint")), ("divider", true),
                ("height", 48), ("$bind", "osd_notify"), ("onChange", "osd_notify"), ("style", switchStyle)),
            J(("type", "row"), ("height", 30), ("gap", 8), ("align", "center"), ("children", new object[]
            {
                J(("type", "text"), ("text", T("opt.format")), ("width", 68), ("height", 30),
                    ("style", J(("fontSize", 12.5), ("color", "@text.secondary")))),
                J(("type", "tabs"), ("id", "wav_format"), ("weight", 1), ("height", 30),
                    ("$bind", "wav_format"), ("options", fmtOpts), ("onChange", "wav_format"), ("style", tabsStyle))
            })),
            J(("type", "row"), ("height", 30), ("gap", 8), ("align", "center"), ("children", new object[]
            {
                J(("type", "text"), ("text", T("opt.retention")), ("width", 68), ("height", 30),
                    ("style", J(("fontSize", 12.5), ("color", "@text.secondary")))),
                J(("type", "tabs"), ("id", "retention"), ("weight", 1), ("height", 30),
                    ("$bind", "retention"), ("options", retOpts), ("onChange", "retention"), ("style", tabsStyle))
            })),
            J(("type", "divider"), ("height", 1)),
            J(("type", "row"), ("height", 28), ("gap", 8), ("align", "center"), ("children", new object[]
            {
                J(("type", "text"), ("id", "privacy_text"), ("$bind", "privacy_text"),
                    ("weight", 1), ("height", 28), ("style", J(("fontSize", 11.5), ("color", "@text.secondary")))),
                J(("type", "secondary_button"), ("id", "clear_buf"), ("text", T("btn.clear_ram")),
                    ("onClick", "clear_buf"), ("width", 80), ("height", 26), ("style", J(("fontSize", 12), ("radius", 6))))
            }))
        };

        return J(
            ("type", "collapsible"),
            ("id", "settings_panel"),
            ("title", T("settings.title")),
            ("icon", "Settings"),
            ("headerHeight", 38),
            ("padding", 14),
            ("gap", 8),
            ("$bind", "settings_open"),
            ("onChange", "settings_open"),
            ("children", items));
    }

    async Task UpdateNavBadge(bool live)
    {
        if (!patchNavSupported || navBadgeLive == live) return;
        navBadgeLive = live;
        await Send(J(
            ("type", "ui.patch_nav"),
            ("id", ViewId),
            ("ui", live ? J(("badge", "LIVE"), ("badgeColor", "@success")) : J(("badge", "")))));
    }

    async Task SyncTrayMenu(bool fullRebuild = false)
    {
        if (!traySupported) return;
        string saveLbl = TraySaveLabel();
        string pauseLbl = paused ? T("tray.resume") : T("tray.pause");
        if (!fullRebuild && saveLbl == lastTraySaveLabel && pauseLbl == lastTrayPauseLabel) return;
        lastTraySaveLabel = saveLbl;
        lastTrayPauseLabel = pauseLbl;

        if (!fullRebuild)
        {
            await Send(J(("type", "ui.patch_state"), ("id", TrayViewId),
                ("ui", J(("tray_save", saveLbl), ("tray_pause", pauseLbl)))));
            return;
        }

        var menu = new object[]
        {
            J(("label", T("title")), ("icon", "History"), ("items", new object[]
            {
                J(("label", "$state.tray_save"), ("value", "save_now"), ("icon", "Check")),
                J(("label", "$state.tray_pause"), ("value", "toggle_pause"), ("icon", paused ? "Play" : "Pause")),
                J(("separator", true)),
                J(("label", T("tray.open")), ("value", "open_page"), ("openPage", ViewId), ("icon", "Speaker"))
            }))
        };
        await Send(J(
            ("type", "ui.set_view"),
            ("id", TrayViewId),
            ("ui", J(
                ("slot", "tray.menu"),
                ("state", J(("tray_save", saveLbl), ("tray_pause", pauseLbl))),
                ("menu", menu)))));
    }

    // Full structural view mount: ONLY call on initial setup, language change, clip list change, or routed track list change!
    async Task View()
    {
        double nowMs = MonoClock.NowMs;
        var (_, _, _, _, isLive) = ComputeOverview(nowMs);
        meterSyncDueAt = 0;

        var nodes = new List<object>
        {
            PageHeader(),
            MainCard(nowMs),
            ClipsCard(),
            SettingsPanel()
        };

        var state = BuildStateMap(nowMs, includeMeter: true);
        var ui = J(
            ("slot", "main.sidebar"),
            ("title", T("title")),
            ("titles", J(("zh-CN", "音频时光机"), ("zh-TW", "音訊時光機"), ("en-US", "Audio Replay"))),
            ("nav", J(("icon", "History"))),
            ("state", state),
            ("root", J(("type", "scroll"), ("padding", 18), ("gap", 12), ("children", nodes))));

        await Send(J(("type", "ui.set_view"), ("id", ViewId), ("ui", ui)));
        await UpdateNavBadge(isLive);
        await SyncTrayMenu(fullRebuild: false);
    }

    // Animation-preserving state patch: updates ALL bound controls in-place without destroying UiElements or resetting scroll!
    async Task PatchStateAsync(bool syncMeter = false)
    {
        if (!registered) return;
        double nowMs = MonoClock.NowMs;
        var (_, _, _, _, isLive) = ComputeOverview(nowMs);

        string desiredMeter = ComputeMeterSource();
        bool meterChanged = desiredMeter != lastSentMeterSrc;
        bool allowMeterNow = syncMeter && meterChanged &&
                             Environment.TickCount64 - lastInteractiveAnimAt >= AnimationGuardMs;
        if (meterChanged && !allowMeterNow)
            meterSyncDueAt = Math.Max(meterSyncDueAt, lastInteractiveAnimAt + AnimationGuardMs);
        else if (!meterChanged)
            meterSyncDueAt = 0;

        var patch = BuildStateMap(nowMs, includeMeter: allowMeterNow);
        await Send(J(("type", "ui.patch_state"), ("id", ViewId), ("ui", patch)));
        await UpdateNavBadge(isLive);
        await SyncTrayMenu(fullRebuild: false);
    }

    async Task PatchLiveTelemetry()
    {
        if (suspended) return;
        double nowMs = MonoClock.NowMs;
        var (stats, heroTitle, badgeText, badgeIdle, isLive) = ComputeOverview(nowMs);
        double fillPct = Math.Clamp(Math.Round(stats.AudibleSeconds / replaySeconds * 100.0, 1), 0, 100);
        string privacyText = F("privacy.fmt", WavStorage.FormatBytes(TotalRamBytes()));
        var (subHint, subErr) = ComputeSubHint();

        if (Math.Abs(fillPct - lastSentFill) < 0.2 &&
            badgeText == lastSentBadge &&
            badgeIdle == lastSentBadgeIdle &&
            heroTitle == lastSentHeroTitle &&
            privacyText == lastSentPrivacy &&
            subHint == lastSentSubHint &&
            subErr == lastSentNoticeErr)
        {
            return;
        }

        lastSentFill = fillPct;
        lastSentBadge = badgeText;
        lastSentBadgeIdle = badgeIdle;
        lastSentHeroTitle = heroTitle;
        lastSentPrivacy = privacyText;
        lastSentSubHint = subHint;
        lastSentNoticeErr = subErr;

        await Send(J(
            ("type", "ui.patch_state"),
            ("id", ViewId),
            ("ui", J(
                ("hero_title", heroTitle),
                ("recorded_badge", badgeText),
                ("badge_idle", badgeIdle),
                ("fill_pct", fillPct),
                ("privacy_text", privacyText),
                ("sub_hint", subHint),
                ("notice_is_err", subErr)))));
        await UpdateNavBadge(isLive);
    }

    async Task StartSaveAsync(int requestedSeconds, string sourceOverride, bool showOsd, string? actionReplyId = null)
    {
        if (actionReplyId == null)
        {
            long tick = Environment.TickCount64;
            if (savingBusy || tick - lastManualSaveAt < 500) return;
            lastManualSaveAt = tick;
        }

        double nowMs = MonoClock.NowMs;
        int durSec = requestedSeconds <= 0 ? replaySeconds : Math.Clamp(requestedSeconds, 1, replaySeconds);
        double durMs = durSec * 1000.0;

        var snapshots = new List<(string Label, TrackSnapshot Snap)>();
        bool mixTogether = false;

        if (sourceOverride.StartsWith("track:", StringComparison.Ordinal) &&
            int.TryParse(sourceOverride.AsSpan(6), out int idx) && idx >= 0 && idx < routedTracks.Count)
        {
            var tr = routedTracks[idx];
            double endMs = tr.IsClosed ? Math.Max(tr.ClosedAtMs, tr.LastAudibleEndMs) : Math.Max(nowMs, tr.LastAudibleEndMs);
            if (tr.SnapshotWindow(endMs - durMs, endMs) is { } snap)
                snapshots.Add((tr.Label, snap));
        }
        else
        {
            string resolved = ResolveSaveMode(sourceOverride, nowMs);
            if (resolved == "device")
            {
                double endMs = Math.Max(nowMs, deviceTrack.LastAudibleEndMs);
                if (deviceTrack.SnapshotWindow(endMs - durMs, endMs) is { } snap)
                {
                    string lbl = activeTapDeviceName.Length > 0 ? activeTapDeviceName : deviceTrack.Label;
                    snapshots.Add((lbl, snap));
                }
            }
            else if (resolved == "rescue_latest")
            {
                var best = routedTracks.Where(t => t.IsClosed).OrderByDescending(t => t.LastAudibleEndMs).FirstOrDefault();
                if (best != null)
                {
                    double endMs = Math.Max(best.ClosedAtMs, best.LastAudibleEndMs);
                    if (best.SnapshotWindow(endMs - durMs, endMs) is { } snap)
                        snapshots.Add((best.Label, snap));
                }
            }
            else
            {
                mixTogether = resolved == "routed_mix";
                var targets = routedTracks.Where(t => !t.IsClosed).ToList();
                if (targets.Count == 0)
                    targets = routedTracks.Where(t => t.IsClosed).OrderByDescending(t => t.LastAudibleEndMs).Take(4).ToList();

                double refEnd = nowMs;
                foreach (var tr in targets)
                {
                    double end = tr.IsClosed ? Math.Max(tr.ClosedAtMs, tr.LastAudibleEndMs) : Math.Max(nowMs, tr.LastAudibleEndMs);
                    if (end > refEnd) refEnd = end;
                }
                foreach (var tr in targets)
                {
                    if (tr.SnapshotWindow(refEnd - durMs, refEnd) is { } snap)
                        snapshots.Add((tr.Label, snap));
                }
            }
        }

        if (snapshots.Count == 0)
        {
            string msg = F("msg.empty_silence", durSec);
            SetNotice(msg, failed: false);
            await FinishEmptySaveAsync(msg, showOsd, actionReplyId);
            return;
        }

        savingBusy = true;
        await PatchStateAsync();

        string saveFolder = EffectiveSaveFolder();
        bool useMono = mono;
        bool useTrim = trimSilence;
        int keepLimit = retentionLimit;
        string mixFmt = T("mix.label");

        _ = Task.Run(() =>
        {
            var created = new List<ClipRecord>();
            string errorCode = "";
            try
            {
                if (mixTogether && snapshots.Count > 1)
                {
                    var mixed = ReplayTrack.MixSnapshots(snapshots.Select(s => s.Snap).ToList());
                    var finalPcm = mixed != null ? ReplayTrack.FinalizeClip(mixed, useTrim, useMono) : null;
                    if (finalPcm == null)
                    {
                        errorCode = "empty";
                    }
                    else
                    {
                        string mixLabel = snapshots.Count == 2
                            ? $"{snapshots[0].Label}+{snapshots[1].Label}"
                            : string.Format(CultureInfo.InvariantCulture, mixFmt, snapshots.Count);
                        var res = WavStorage.WriteWavAtomic(saveFolder, mixLabel, finalPcm, ReplayTrack.SampleRate, useMono);
                        if (res.Ok && res.Clip != null) created.Add(res.Clip);
                        else errorCode = res.ErrorCode;
                    }
                }
                else
                {
                    foreach (var (lbl, snap) in snapshots)
                    {
                        var finalPcm = ReplayTrack.FinalizeClip(snap.StereoPcm, useTrim, useMono);
                        if (finalPcm == null) continue;
                        var res = WavStorage.WriteWavAtomic(saveFolder, lbl, finalPcm, ReplayTrack.SampleRate, useMono);
                        if (res.Ok && res.Clip != null) created.Add(res.Clip);
                        else if (errorCode.Length == 0) errorCode = res.ErrorCode;
                    }
                    if (created.Count == 0 && errorCode.Length == 0) errorCode = "empty";
                }
            }
            catch
            {
                errorCode = "io_error";
            }

            callbacks.Enqueue(() => CompleteSaveAsync(created, errorCode, durSec, saveFolder, keepLimit, showOsd, actionReplyId));
            wake.Set();
        });
    }

    string ResolveSaveMode(string sourceOverride, double nowMs)
    {
        if (sourceOverride is "device" or "routed_mix" or "routed_separate") return sourceOverride;
        if (appsOnly) return multiTrackMode == "separate" ? "routed_separate" : "routed_mix";
        if (HasLiveRoutedTracks()) return multiTrackMode == "separate" ? "routed_separate" : "routed_mix";
        var rescued = routedTracks.Where(t => t.IsClosed && nowMs - t.ClosedAtMs <= 20_000.0)
            .OrderByDescending(t => t.LastAudibleEndMs).FirstOrDefault();
        if (rescued != null && rescued.LastAudibleEndMs > deviceTrack.LastAudibleEndMs)
            return "rescue_latest";
        return "device";
    }

    async Task FinishEmptySaveAsync(string msg, bool showOsd, string? actionReplyId)
    {
        if (actionReplyId != null)
            await Send(J(("type", "result"), ("id", actionReplyId), ("ok", false), ("text", msg)));
        if (showOsd && osdNotify) await SendOsd(msg);
        await PatchStateAsync();
    }

    async Task CompleteSaveAsync(
        List<ClipRecord> created,
        string errorCode,
        int requestedSec,
        string saveFolder,
        int keepLimit,
        bool showOsd,
        string? actionReplyId)
    {
        savingBusy = false;
        if (created.Count > 0)
        {
            for (int i = created.Count - 1; i >= 0; i--) clips.Insert(0, created[i]);
            WavStorage.ApplyRetention(clips, saveFolder, keepLimit);
            WavStorage.SaveHistory(dataDir, clips);

            string summary = created.Count == 1
                ? F("msg.saved_one", created[0].DurationSec, created[0].SourceLabel, WavStorage.FormatBytes(created[0].SizeBytes))
                : F("msg.saved_multi", created.Count, WavStorage.FormatBytes(created.Sum(c => c.SizeBytes)));
            SetNotice(summary, failed: false);

            if (actionReplyId != null)
            {
                var files = created.Select(c => J(
                    ("fileName", c.FileName),
                    ("path", c.FullPath),
                    ("source", c.SourceLabel),
                    ("durationSec", c.DurationSec),
                    ("sizeBytes", c.SizeBytes))).ToArray();
                await Send(J(("type", "result"), ("id", actionReplyId), ("ok", true), ("text", summary),
                    ("payload", J(("saved", created.Count), ("files", files)))));
            }
            if (showOsd && osdNotify) await SendOsd(summary);
            await View(); // New clip added to Recent Clips list -> structural refresh
            return;
        }

        string msg = errorCode switch
        {
            "empty" => F("msg.empty_silence", requestedSec),
            "disk_low" => T("err.disk_low"),
            "folder_unwritable" => T("err.folder_unwritable"),
            _ => T("err.io_error")
        };
        bool failed = errorCode != "empty";
        SetNotice(msg, failed: failed);
        if (actionReplyId != null)
            await Send(J(("type", "result"), ("id", actionReplyId), ("ok", false), ("text", msg)));
        if (showOsd && osdNotify) await SendOsd(msg);
        await PatchStateAsync();
    }

    void ClearAllBuffers()
    {
        deviceTrack.Clear();
        for (int i = routedTracks.Count - 1; i >= 0; i--)
        {
            routedTracks[i].Clear();
            if (routedTracks[i].IsClosed) routedTracks.RemoveAt(i);
        }
    }

    bool ShouldSuppressPreviewEcho()
    {
        if (!preview.IsPlaying) return false;
        if (IsFollowingDefault()) return true;
        string defId = Volatile.Read(ref currentDefaultDeviceId);
        return defId.Length > 0 && string.Equals(activeTapDeviceId, defId, StringComparison.OrdinalIgnoreCase);
    }

    async Task HandleTapOpen(JsonElement j)
    {
        string stream = Wire.Str(j, "stream"), map = Wire.Str(j, "map"), sig = Wire.Str(j, "signal");
        if (pendingTapRequest == null || stream.Length == 0 || map.Length == 0 || sig.Length == 0) return;
        pendingTapOpened++;

        try
        {
            var next = new RingConsumer(stream, map, sig, deviceTrack, err =>
            {
                callbacks.Enqueue(async () =>
                {
                    if (activeTapStream == stream)
                    {
                        StopActiveTapOnly();
                        tapRetryAt = Environment.TickCount64 + 800;
                        await PatchStateAsync(syncMeter: true);
                    }
                });
                wake.Set();
            }, suppressWrite: ShouldSuppressPreviewEcho);
            var old = tapConsumer;
            tapConsumer = next;
            activeTapStream = stream;
            activeTapDeviceId = pendingTapDeviceId;
            activeTapDeviceName = pendingTapDeviceName;
            deviceTrack.Label = activeTapDeviceName;
            old?.Dispose();
        }
        catch
        {
            pendingTapOpened = 0;
        }
        await Task.CompletedTask;
    }

    async Task HandleTapReply(JsonElement j)
    {
        if (pendingTapRequest == null || Wire.Str(j, "id") != pendingTapRequest) return;
        bool ok = Wire.Str(j, "type") == "reply" && j.TryGetProperty("ok", out var okEl) && okEl.ValueKind == JsonValueKind.True;
        pendingTapRequest = null;
        if (!ok || pendingTapOpened < 1 || tapConsumer == null)
        {
            StopTapLocal();
            if (++tapRetryCount <= 3)
                tapRetryAt = Environment.TickCount64 + tapRetryCount * 700;
            await PatchStateAsync(syncMeter: true);
            return;
        }
        tapRetryCount = 0;
        tapRetryAt = 0;
        await PatchStateAsync(syncMeter: true);
    }

    async Task HandleCaptureOpen(JsonElement j)
    {
        string stream = Wire.Str(j, "stream"), map = Wire.Str(j, "map"), sig = Wire.Str(j, "signal");
        if (stream.Length == 0 || map.Length == 0 || sig.Length == 0) return;

        string src = "", kind = "app", label = "", group = "";
        if (j.TryGetProperty("payload", out var meta) && meta.ValueKind == JsonValueKind.Object)
        {
            src = Wire.Str(meta, "source");
            kind = Wire.Str(meta, "kind", "app");
            label = Wire.Str(meta, "label");
            group = Wire.Str(meta, "group");
        }
        if (string.IsNullOrWhiteSpace(label))
            label = kind == "external" ? "External" : src.Length > 0 ? src : "App";

        double nowMs = MonoClock.NowMs;
        ReplayTrack? track = null;
        if (src.StartsWith("app:", StringComparison.Ordinal))
            track = routedTracks.FirstOrDefault(t => t.IsClosed && t.Key == src && nowMs - t.ClosedAtMs <= 10_000.0);

        if (track != null)
        {
            track.ClosedAtMs = 0;
            track.ActiveStreamId = stream;
            track.Label = label;
            track.GroupId = group;
        }
        else
        {
            while (routedTracks.Count >= MaxRoutedTracks)
            {
                var victim = routedTracks.Where(t => t.IsClosed).OrderBy(t => t.ClosedAtMs).FirstOrDefault();
                if (victim == null) break;
                victim.Clear();
                routedTracks.Remove(victim);
            }
            string key = src.StartsWith("app:", StringComparison.Ordinal) ? src : stream;
            track = new ReplayTrack(key, label, kind, group, replaySeconds) { ActiveStreamId = stream };
            routedTracks.Insert(0, track);
        }

        try
        {
            var consumer = new RingConsumer(stream, map, sig, track, _ =>
            {
                callbacks.Enqueue(() => HandleStreamClose(stream));
                wake.Set();
            });
            routedConsumers[stream] = consumer;
            autoTapResumeAtMs = 0;
            if (paused) await Send(J(("type", "flow"), ("stream", stream), ("value", "pause")));
            await ReconcileTapAsync();
            await View(); // Routed app row added -> structural refresh
        }
        catch
        {
            track.ClosedAtMs = nowMs;
            track.ActiveStreamId = null;
        }
    }

    async Task HandleStreamClose(string stream)
    {
        if (stream.Length == 0) return;
        if (routedConsumers.Remove(stream, out var consumer))
        {
            consumer.Dispose();
            consumer.Track.ActiveStreamId = null;
            consumer.Track.ClosedAtMs = MonoClock.NowMs;
            if (!appsOnly && !HasLiveRoutedTracks())
                autoTapResumeAtMs = MonoClock.NowMs + 1500.0;
            await View(); // Routed app switched to rescue state -> structural refresh
            return;
        }

        if (stream == activeTapStream)
        {
            StopActiveTapOnly();
            if (pendingTapRequest == null && ShouldTapDevice(MonoClock.NowMs))
                tapRetryAt = Environment.TickCount64 + 600;
            await PatchStateAsync(syncMeter: true);
        }
    }

    async Task HandleAction(JsonElement j)
    {
        string id = Wire.Str(j, "id");
        string node = Wire.Str(j, "node");
        if (id.Length == 0) return;
        if (node != ActionNode)
        {
            await Send(J(("type", "result"), ("id", id), ("ok", false), ("text", "unknown_node")));
            return;
        }

        int sec = 0;
        string src = "auto";
        bool notify = true;
        if (j.TryGetProperty("parameters", out var p) && p.ValueKind == JsonValueKind.Object)
        {
            if (int.TryParse(Wire.Str(p, "seconds"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
                sec = Math.Clamp(parsed, 0, 300);
            src = Wire.Str(p, "source", "auto");
            string nStr = Wire.Str(p, "notify", "true");
            notify = !nStr.Equals("false", StringComparison.OrdinalIgnoreCase);
        }
        else if (int.TryParse(Wire.Str(j, "value"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int legacySec))
        {
            sec = Math.Clamp(legacySec, 0, 300);
        }

        await StartSaveAsync(sec, src, notify, actionReplyId: id);
    }

    async Task HandleDialogReply(JsonElement j)
    {
        string id = Wire.Str(j, "id");
        if (pendingDialogId == null || id != pendingDialogId) return;
        string? kind = pendingDialogKind;
        string? clipId = pendingDialogClipId;
        pendingDialogId = null;
        pendingDialogKind = null;
        pendingDialogClipId = null;

        bool ok = Wire.Str(j, "type") == "reply" && j.TryGetProperty("ok", out var okEl) && okEl.ValueKind == JsonValueKind.True;
        if (!ok || clipId == null) return;

        int idx = clips.FindIndex(c => c.Id == clipId);
        if (idx < 0) return;
        var clip = clips[idx];

        if (kind == "delete")
        {
            if (preview.PlayingClipId == clip.Id) preview.Stop();
            try { if (File.Exists(clip.FullPath)) File.Delete(clip.FullPath); } catch { }
            clips.RemoveAt(idx);
            WavStorage.SaveHistory(dataDir, clips);
            SetNotice(F("msg.deleted", clip.FileName));
            await View(); // Clip row removed
            return;
        }

        if (kind == "rename")
        {
            string inputName = Wire.Str(j, "text");
            if (!WavStorage.IsSafeClipFileName(inputName, out string cleanStem))
            {
                SetNotice(T("err.invalid_name"), failed: true);
                await PatchStateAsync();
                return;
            }
            string newFileName = cleanStem + ".wav";
            string? folder = Path.GetDirectoryName(clip.FullPath);
            if (string.IsNullOrEmpty(folder) || !File.Exists(clip.FullPath))
            {
                SetNotice(T("err.file_missing"), failed: true);
                await PatchStateAsync();
                return;
            }
            string newPath = Path.Combine(folder, newFileName);
            if (string.Equals(clip.FullPath, newPath, StringComparison.OrdinalIgnoreCase)) return;
            if (File.Exists(newPath))
            {
                SetNotice(T("err.name_exists"), failed: true);
                await PatchStateAsync();
                return;
            }
            try
            {
                if (preview.PlayingClipId == clip.Id) preview.Stop();
                File.Move(clip.FullPath, newPath);
                clips[idx] = clip with { FileName = newFileName, FullPath = newPath };
                WavStorage.SaveHistory(dataDir, clips);
                SetNotice(F("msg.renamed", newFileName));
                await View(); // Clip title changed
            }
            catch
            {
                SetNotice(T("err.io_error"), failed: true);
                await PatchStateAsync();
            }
        }
    }

    async Task HandleTrayEvent(JsonElement j)
    {
        switch (Wire.Str(j, "value"))
        {
            case "save_now":
                await StartSaveAsync(0, "auto", showOsd: true);
                break;
            case "toggle_pause":
                await SetPausedAsync(!paused, fromInteractiveControl: false);
                break;
        }
    }

    async Task SetPausedAsync(bool nextPaused, bool fromInteractiveControl)
    {
        if (nextPaused == paused) return;
        paused = nextPaused;
        if (fromInteractiveControl) lastInteractiveAnimAt = Environment.TickCount64;
        SetNotice("");
        SaveSettings();
        await SyncRoutedFlowAsync();
        await ReconcileTapAsync();
        await SyncTrayMenu(fullRebuild: true);
        await PatchStateAsync(syncMeter: !fromInteractiveControl);
    }

    async Task HandleUiEvent(JsonElement j)
    {
        string viewId = Wire.Str(j, "id");
        if (viewId == TrayViewId)
        {
            await HandleTrayEvent(j);
            return;
        }
        if (viewId != ViewId) return;

        string node = Wire.Str(j, "node"), verb = Wire.Str(j, "verb"), val = Wire.Str(j, "value");

        if (verb == "change")
        {
            switch (node)
            {
                case "recording_toggle":
                    bool wantRecord = val is "true" or "True" or "1";
                    await SetPausedAsync(!wantRecord, fromInteractiveControl: true);
                    return;

                case "replay_sec":
                    lastInteractiveAnimAt = Environment.TickCount64;
                    int nextSec = ParseDuration(val);
                    if (nextSec != replaySeconds)
                    {
                        replaySeconds = nextSec;
                        deviceTrack.SetWindowSeconds(replaySeconds);
                        foreach (var tr in routedTracks) tr.SetWindowSeconds(replaySeconds);
                        SaveSettings();
                        await PatchStateAsync();
                    }
                    return;

                case "capture_mode":
                    lastInteractiveAnimAt = Environment.TickCount64;
                    bool nextAppsOnly = val == T("mode.apps");
                    if (nextAppsOnly != appsOnly)
                    {
                        appsOnly = nextAppsOnly;
                        autoTapResumeAtMs = 0;
                        SetNotice("");
                        SaveSettings();
                        await ReconcileTapAsync();
                        await PatchStateAsync(syncMeter: false);
                    }
                    return;

                case "device_pick":
                    if (!string.IsNullOrWhiteSpace(val) && !string.Equals(val, selectedDeviceId, StringComparison.OrdinalIgnoreCase))
                    {
                        selectedDeviceId = val;
                        SetNotice("");
                        SaveSettings();
                        await ReconcileTapAsync(forceReconnect: true);
                        await PatchStateAsync(syncMeter: false);
                    }
                    return;

                case "multi_mode":
                    lastInteractiveAnimAt = Environment.TickCount64;
                    string nextMulti = val == T("multi.separate") ? "separate" : "mix";
                    if (nextMulti != multiTrackMode)
                    {
                        multiTrackMode = nextMulti;
                        SaveSettings();
                        await PatchStateAsync();
                    }
                    return;

                case "hotkey_bind":
                    if (HotkeyCodec.TryParse(val, out _, out _, out string norm))
                    {
                        hotkeyCombo = norm;
                        hotkeyHintKey = "";
                        SaveSettings();
                        await SyncHotkeyAsync();
                    }
                    else
                    {
                        hotkeyHintKey = "hotkey.need_mod";
                    }
                    await PatchStateAsync();
                    return;

                case "save_folder":
                    if (!string.IsNullOrWhiteSpace(val))
                    {
                        customSaveFolder = val.Trim();
                        SaveSettings();
                        await PatchStateAsync();
                    }
                    return;

                case "wav_format":
                    lastInteractiveAnimAt = Environment.TickCount64;
                    bool nextMono = val == T("format.mono");
                    if (nextMono != mono)
                    {
                        mono = nextMono;
                        SaveSettings();
                        await PatchStateAsync();
                    }
                    return;

                case "trim_silence":
                    lastInteractiveAnimAt = Environment.TickCount64;
                    trimSilence = val is "true" or "True" or "1";
                    SaveSettings();
                    return;

                case "osd_notify":
                    lastInteractiveAnimAt = Environment.TickCount64;
                    osdNotify = val is "true" or "True" or "1";
                    SaveSettings();
                    return;

                case "retention":
                    lastInteractiveAnimAt = Environment.TickCount64;
                    retentionLimit = val == T("ret.50") ? 50 : val == T("ret.100") ? 100 : 0;
                    SaveSettings();
                    return;

                case "settings_open":
                case "@collapse":
                    settingsExpanded = val is "true" or "True" or "1";
                    return;
            }
            return;
        }

        if (verb != "onClick") return;

        switch (node)
        {
            case "save_primary":
                await StartSaveAsync(0, "auto", showOsd: true);
                return;
            case "clear_buf":
                bool hadClosedRouted = routedTracks.Any(t => t.IsClosed);
                ClearAllBuffers();
                SetNotice(T("msg.cleared"));
                if (hadClosedRouted) await View();
                else await PatchStateAsync();
                return;
            case "hotkey_clear":
                hotkeyCombo = "";
                hotkeyHintKey = "";
                SaveSettings();
                await SyncHotkeyAsync();
                await PatchStateAsync();
                return;
            case "folder_reset":
                customSaveFolder = "";
                SaveSettings();
                await PatchStateAsync();
                return;
            case "open_folder":
                string folder = EffectiveSaveFolder();
                try { Directory.CreateDirectory(folder); } catch { }
                if (!NativeShell.OpenFolder(folder))
                {
                    SetNotice(T("err.folder_unwritable"), failed: true);
                    await PatchStateAsync();
                }
                return;
        }

        if (node.StartsWith("save_track_", StringComparison.Ordinal) &&
            int.TryParse(node.AsSpan(11), out int trackIdx))
        {
            await StartSaveAsync(0, "track:" + trackIdx, showOsd: true);
            return;
        }

        if (node.StartsWith("clip_play_", StringComparison.Ordinal) &&
            int.TryParse(node.AsSpan(10), out int playIdx) && playIdx >= 0 && playIdx < clips.Count)
        {
            var clip = clips[playIdx];
            if (preview.PlayingClipId == clip.Id)
            {
                preview.Stop();
                await View();
                return;
            }
            bool started = preview.Start(
                clip.Id,
                clip.FullPath,
                onStopped: () => { callbacks.Enqueue(() => View()); wake.Set(); },
                onError: _ => { callbacks.Enqueue(() => { SetNotice(T("err.preview_fail"), failed: true); return View(); }); wake.Set(); });
            if (!started)
            {
                SetNotice(T("err.preview_fail"), failed: true);
                await PatchStateAsync();
                return;
            }
            await View();
            return;
        }

        if (node.StartsWith("clip_reveal_", StringComparison.Ordinal) &&
            int.TryParse(node.AsSpan(12), out int revIdx) && revIdx >= 0 && revIdx < clips.Count)
        {
            var clip = clips[revIdx];
            if (!NativeShell.RevealFile(clip.FullPath))
            {
                SetNotice(T("err.file_missing"), failed: true);
                clips.RemoveAt(revIdx);
                WavStorage.SaveHistory(dataDir, clips);
                await View();
            }
            return;
        }

        if (node.StartsWith("clip_rename_", StringComparison.Ordinal) &&
            int.TryParse(node.AsSpan(12), out int renIdx) && renIdx >= 0 && renIdx < clips.Count)
        {
            if (pendingDialogId != null) return;
            var clip = clips[renIdx];
            string dlgId = "dlg_" + Guid.NewGuid().ToString("N");
            pendingDialogId = dlgId;
            pendingDialogKind = "rename";
            pendingDialogClipId = clip.Id;
            await Send(J(
                ("type", "ui.prompt"),
                ("id", dlgId),
                ("text", T("clips.rename_prompt")),
                ("value", Path.GetFileNameWithoutExtension(clip.FileName)),
                ("ui", J(("maxLength", 96)))));
            return;
        }

        if (node.StartsWith("clip_del_", StringComparison.Ordinal) &&
            int.TryParse(node.AsSpan(9), out int delIdx) && delIdx >= 0 && delIdx < clips.Count)
        {
            if (pendingDialogId != null) return;
            var clip = clips[delIdx];
            string dlgId = "dlg_" + Guid.NewGuid().ToString("N");
            pendingDialogId = dlgId;
            pendingDialogKind = "delete";
            pendingDialogClipId = clip.Id;
            await Send(J(
                ("type", "ui.confirm"),
                ("id", dlgId),
                ("text", F("clips.delete_confirm", clip.FileName))));
        }
    }

    static bool Has(JsonElement j, string array, string value) =>
        j.TryGetProperty(array, out var list) && list.ValueKind == JsonValueKind.Array &&
        list.EnumerateArray().Any(v => v.ValueKind == JsonValueKind.String && v.GetString() == value);

    public async Task Run(string token)
    {
        using var pipeStop = new CancellationTokenSource();
        var incoming = Channel.CreateBounded<string>(new BoundedChannelOptions(128)
        {
            SingleReader = true,
            SingleWriter = true,
            FullMode = BoundedChannelFullMode.Wait
        });

        var readerTask = Task.Run(async () =>
        {
            try
            {
                while (!pipeStop.IsCancellationRequested)
                {
                    string? line = await input.ReadLineAsync(pipeStop.Token);
                    if (line == null || line.Length > 10_485_760) break;
                    if (line.Length > 0)
                        await incoming.Writer.WriteAsync(line, pipeStop.Token);
                }
            }
            catch { }
            finally { incoming.Writer.TryComplete(); }
        });

        try
        {
            RefreshDefaultDeviceCache();
            await Send(J(("type", "hello"), ("api", 1), ("token", token)));
            Task<bool> pendingRead = incoming.Reader.WaitToReadAsync().AsTask();
            long lastPing = Environment.TickCount64;
            long lastPrune = Environment.TickCount64;
            long capsCheckAt = 0;

            deviceWatcher = new DeviceWatcher(() =>
            {
                Interlocked.Exchange(ref deviceChangeDueAt, Environment.TickCount64 + 180);
                wake.Set();
            });

            for (;;)
            {
                while (callbacks.TryDequeue(out var cb)) await cb();

                long now = Environment.TickCount64;
                double nowMs = MonoClock.NowMs;
                int heartbeatDue = (int)Math.Max(50, 3500 - (now - lastPing));
                int waitMs = heartbeatDue;

                long devDue = Interlocked.Read(ref deviceChangeDueAt);
                if (devDue > 0) waitMs = Math.Min(waitMs, (int)Math.Max(10, devDue - now));
                if (pendingTapRequest != null) waitMs = Math.Min(waitMs, 250);
                if (tapRetryAt > 0) waitMs = Math.Min(waitMs, (int)Math.Max(50, tapRetryAt - now));
                if (meterSyncDueAt > 0) waitMs = Math.Min(waitMs, (int)Math.Max(20, meterSyncDueAt - now));
                if (autoTapResumeAtMs > 0) waitMs = Math.Min(waitMs, (int)Math.Max(50, autoTapResumeAtMs - nowMs));
                if (!suspended && registered && !paused) waitMs = Math.Min(waitMs, 250);

                wake.Reset();
                var completed = await Task.WhenAny(pendingRead, wake.WaitTask, Task.Delay(waitMs));
                if (completed == pendingRead)
                {
                    if (!await pendingRead) break;
                    while (incoming.Reader.TryRead(out string? line))
                    {
                        using var doc = JsonDocument.Parse(line);
                        var j = doc.RootElement;
                        switch (Wire.Str(j, "type"))
                        {
                            case "configure":
                                var nextLang = Strings.Parse(Wire.Str(j, "language"));
                                if (!registered)
                                {
                                    lang = nextLang;
                                    dataDir = Wire.Str(j, "data");
                                    LoadSettings();
                                    clips = WavStorage.LoadHistory(dataDir);
                                    capsCheckAt = Environment.TickCount64;
                                    await Send(J(("type", "register"), ("verb", "host.describe"),
                                        ("nodes", new[] { TapNode, CaptureNode, ActionNode })));
                                    registered = true;
                                    SetNotice(T("err.checking"));
                                    await View();
                                }
                                else if (nextLang != lang)
                                {
                                    lang = nextLang;
                                    await SyncTrayMenu(fullRebuild: true);
                                    await View();
                                }
                                break;

                            case "shutdown":
                                return;

                            case "host.capabilities" when registered:
                                if (j.TryGetProperty("capabilities", out var caps))
                                {
                                    tapSupported = Has(caps, "features", "audio.tap") && Has(caps, "permissions", "audio.background");
                                    patchNavSupported = Has(caps, "features", "ui.patch_nav");
                                    osdSupported = Has(caps, "features", "osd.show") || Has(caps, "permissions", "osd.show");
                                    hotkeySupported = Has(caps, "features", "hotkeys.register");
                                    traySupported = Has(caps, "slots", "tray.menu");
                                }
                                SetNotice(tapSupported ? "" : T("err.unsupported"), failed: !tapSupported);
                                await SyncHotkeyAsync();
                                await SyncTrayMenu(fullRebuild: true);
                                await ReconcileTapAsync();
                                await PatchStateAsync(syncMeter: true);
                                break;

                            case "hotkeys.result" when registered && Wire.Str(j, "id") == HotkeyId:
                                bool hkOk = j.TryGetProperty("ok", out var hkOkEl) && hkOkEl.ValueKind == JsonValueKind.True;
                                hotkeyActive = hkOk && hotkeyCombo.Length > 0;
                                hotkeyConflict = !hkOk && hotkeyCombo.Length > 0;
                                await PatchStateAsync();
                                break;

                            case "hotkey" when registered && Wire.Str(j, "id") == HotkeyId:
                                await StartSaveAsync(0, "auto", showOsd: true);
                                break;

                            case "ui.suspend" when registered && Wire.Str(j, "id") == ViewId:
                                suspended = true;
                                break;

                            case "ui.resume" when registered && Wire.Str(j, "id") == ViewId:
                                suspended = false;
                                if (clips.RemoveAll(c => !File.Exists(c.FullPath)) > 0)
                                {
                                    WavStorage.SaveHistory(dataDir, clips);
                                    await View();
                                }
                                else
                                {
                                    await PatchLiveTelemetry();
                                }
                                break;

                            case "open" when registered:
                                string openNode = Wire.Str(j, "node");
                                if (openNode == TapNode) await HandleTapOpen(j);
                                else if (openNode == CaptureNode) await HandleCaptureOpen(j);
                                break;

                            case "close" when registered:
                                await HandleStreamClose(Wire.Str(j, "stream"));
                                break;

                            case "action" when registered:
                                await HandleAction(j);
                                break;

                            case "reply" or "ui.error" when registered:
                                string rid = Wire.Str(j, "id");
                                if (rid == pendingTapRequest) await HandleTapReply(j);
                                else if (rid == pendingDialogId) await HandleDialogReply(j);
                                break;

                            case "ui.event" when registered:
                                await HandleUiEvent(j);
                                break;
                        }
                    }
                    pendingRead = incoming.Reader.WaitToReadAsync().AsTask();
                }

                while (callbacks.TryDequeue(out var cb)) await cb();

                now = Environment.TickCount64;
                nowMs = MonoClock.NowMs;

                if (now - lastPing >= 3500)
                {
                    await Send(J(("type", "heartbeat")));
                    lastPing = now;
                }

                if (now - lastPrune >= 3000)
                {
                    if (PruneTracksAndEnforceLimits(nowMs)) await View();
                    lastPrune = now;
                }

                if (registered && !tapSupported && capsCheckAt > 0 && now - capsCheckAt > 4000)
                {
                    capsCheckAt = 0;
                    SetNotice(T("err.unsupported"), failed: true);
                    await PatchStateAsync();
                }

                if (pendingTapRequest != null && now - pendingTapAt > 5000)
                {
                    StopTapLocal();
                    if (++tapRetryCount <= 3) tapRetryAt = now + 1000;
                    await PatchStateAsync(syncMeter: true);
                }

                long dueDev = Interlocked.Read(ref deviceChangeDueAt);
                if (dueDev > 0 && now >= dueDev)
                {
                    Interlocked.Exchange(ref deviceChangeDueAt, 0);
                    RefreshDefaultDeviceCache();
                    if (registered)
                    {
                        await ReconcileTapAsync();
                        await PatchStateAsync(syncMeter: true);
                    }
                }

                if (tapRetryAt > 0 && now >= tapRetryAt)
                {
                    tapRetryAt = 0;
                    if (registered)
                    {
                        await ReconcileTapAsync(forceReconnect: true);
                        await PatchStateAsync(syncMeter: true);
                    }
                }

                if (autoTapResumeAtMs > 0 && nowMs >= autoTapResumeAtMs)
                {
                    autoTapResumeAtMs = 0;
                    if (registered)
                    {
                        await ReconcileTapAsync();
                        await PatchStateAsync(syncMeter: true);
                    }
                }

                if (meterSyncDueAt > 0 && now >= meterSyncDueAt)
                {
                    meterSyncDueAt = 0;
                    if (registered)
                        await PatchStateAsync(syncMeter: true);
                }

                if (registered && !suspended)
                    await PatchLiveTelemetry();
            }
        }
        finally
        {
            pipeStop.Cancel();
            preview.Dispose();
            deviceWatcher?.Dispose();
            StopTapLocal();
            foreach (var c in routedConsumers.Values) c.Dispose();
            routedConsumers.Clear();
            ClearAllBuffers();
            try { await readerTask.WaitAsync(TimeSpan.FromMilliseconds(150)); } catch { }
        }
    }
}

internal static class Program
{
    public static async Task<int> Main()
    {
        string? pipe = Environment.GetEnvironmentVariable("SR_PLUGIN_PIPE");
        string? token = Environment.GetEnvironmentVariable("SR_PLUGIN_TOKEN");
        if (string.IsNullOrEmpty(pipe) || string.IsNullOrEmpty(token)) return 2;
        try
        {
            // Keep COM MTA initialized for the entire process lifetime so CoreAudio IMMNotificationClient stays valid.
            using var mta = new CoreAudio.Apartment();
            using var client = new NamedPipeClientStream(".", pipe, PipeDirection.InOut, PipeOptions.Asynchronous);
            await client.ConnectAsync(3000);
            await new App(client).Run(token);
            return 0;
        }
        catch (Exception ex)
        {
            try { Console.Error.WriteLine(ex.ToString()); } catch { }
            return 3;
        }
    }
}
