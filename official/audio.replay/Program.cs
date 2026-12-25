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

    readonly StreamReader input = new(pipe, new UTF8Encoding(false), false, 4096, true);
    readonly StreamWriter output = new(pipe, new UTF8Encoding(false), 4096, true) { AutoFlush = true, NewLine = "\n" };
    readonly AsyncSignal wake = new();
    readonly ConcurrentQueue<Func<Task>> callbacks = new();
    readonly WavPreviewPlayer preview = new();

    // Settings (unified, minimal)
    string dataDir = "";
    bool routedOnly; // false = Auto (device loopback + auto-switch to canvas routes); true = canvas routes only
    string selectedDeviceId = CoreAudio.SystemDefaultRenderId;
    int replaySeconds = 30; // 15 | 30 | 60 | 120 | 300 — unified buffer & save length!
    string multiTrackMode = "mix"; // mix | separate
    string hotkeyCombo = HotkeyCodec.DefaultCombo;
    string customSaveFolder = "";
    bool mono;
    bool trimSilence = true;
    bool osdNotify = true;
    int retentionLimit; // 0 | 50 | 100
    bool paused;

    // UI / capabilities state
    Strings.Lang lang = Strings.Lang.ZhCn;
    bool registered;
    bool suspended = true;
    bool moreExpanded;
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

    string statusText = "";
    bool statusFailed;

    // Dialog tracking (ui.prompt / ui.confirm)
    string? pendingDialogId;
    string? pendingDialogKind; // "rename" | "delete"
    string? pendingDialogClipId;

    // Audio tracks & rings
    readonly ReplayTrack deviceTrack = new("device", "System Default", "device", "", 30);
    RingConsumer? tapConsumer;
    string? activeTapStream;
    string activeTapDeviceId = "";
    string activeTapDeviceName = "";
    string? pendingTapRequest;
    string pendingTapDeviceId = "";
    string pendingTapDeviceName = "";
    long pendingTapAt;
    int pendingTapOpened;
    (string Stream, string Map, string Signal) openingTap;
    long tapRetryAt;
    int tapRetryCount;
    double autoTapResumeAtMs;

    readonly List<ReplayTrack> routedTracks = [];
    readonly Dictionary<string, RingConsumer> routedConsumers = new(StringComparer.Ordinal);
    List<ClipRecord> clips = [];

    DeviceWatcher? deviceWatcher;
    long deviceChangeDueAt;

    // Telemetry patch diffing
    double lastPatchedFill = -1;
    string lastPatchedStats = "";
    string lastPatchedStatus = "";
    string lastTraySaveLabel = "";
    string lastTrayPauseLabel = "";

    string T(string key) => Strings.T(lang, key);
    string F(string key, params object[] args) => string.Format(CultureInfo.InvariantCulture, T(key), args);
    static Dictionary<string, object?> J(params (string Key, object? Value)[] fields) => Wire.Object(fields);

    async Task Send(object frame) => await output.WriteLineAsync(Wire.Encode(frame)).WaitAsync(TimeSpan.FromSeconds(5));

    string EffectiveSaveFolder() =>
        string.IsNullOrWhiteSpace(customSaveFolder) ? WavStorage.DefaultSaveFolder(dataDir) : customSaveFolder;

    void SetStatus(string text, bool failed = false)
    {
        statusText = text;
        statusFailed = failed;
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

    void LoadSettings()
    {
        try
        {
            if (dataDir.Length == 0) return;
            string p = Path.Combine(dataDir, "settings.json");
            if (!File.Exists(p) || new FileInfo(p).Length > 32768) return;
            using var doc = JsonDocument.Parse(File.ReadAllText(p));
            var r = doc.RootElement;
            if (r.TryGetProperty("routedOnly", out var ro) && ro.ValueKind is JsonValueKind.True or JsonValueKind.False)
                routedOnly = ro.GetBoolean();
            else
                routedOnly = Wire.Str(r, "sourceMode", "auto") == "routed";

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
                ("routedOnly", routedOnly),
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
        if (paused || !tapSupported || routedOnly) return false;
        return !HasLiveRoutedTracks() && nowMs >= autoTapResumeAtMs;
    }

    bool IsFollowingDefault() =>
        string.IsNullOrWhiteSpace(selectedDeviceId) ||
        string.Equals(selectedDeviceId, CoreAudio.SystemDefaultRenderId, StringComparison.OrdinalIgnoreCase);

    (string Id, string Name)? ResolveTargetDevice()
    {
        if (IsFollowingDefault()) return CoreAudio.GetDefaultRender();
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
        openingTap = default;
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
        openingTap = default;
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

    (TrackStats Stats, string SourceLine, string StatusLabel, string StatusColor, bool IsLive) ComputeOverview(double nowMs)
    {
        bool liveRouted = HasLiveRoutedTracks();
        bool useRouted = routedOnly || liveRouted;

        if (paused)
        {
            var stats = AggregateOverviewStats(useRouted, nowMs);
            return (stats, T("src.paused"), T("status.paused"), "@text.secondary", false);
        }

        if (useRouted)
        {
            var stats = AggregateOverviewStats(true, nowMs);
            var activeNames = routedTracks.Where(t => !t.IsClosed).Select(t => t.Label).Distinct().ToArray();
            if (activeNames.Length == 0)
            {
                bool hasRescued = routedTracks.Any(t => t.IsClosed && t.GetStats(nowMs).HasAudio);
                return (stats, T("src.waiting_route"), hasRescued ? T("status.standby") : T("status.waiting_route"), "@text.secondary", false);
            }
            string names = activeNames.Length <= 2
                ? string.Join(" + ", activeNames)
                : string.Join(" + ", activeNames.Take(2)) + $" +{activeNames.Length - 2}";
            return (stats, F("src.routed_fmt", names),
                stats.HasAudio ? T("status.buffering") : T("status.standby"),
                stats.HasAudio ? "@success" : "@accent", true);
        }

        var devStats = deviceTrack.GetStats(nowMs);
        if (!tapSupported)
            return (devStats, T("err.unsupported"), T("status.check"), "@fail", false);
        if (pendingTapRequest != null && activeTapStream == null)
            return (devStats, T("status.connecting"), T("status.connecting"), "@accent", false);
        if (activeTapStream == null)
            return (devStats, T("src.waiting_device"), T("status.waiting_device"), "@fail", false);

        string devName = activeTapDeviceName.Length > 0 ? activeTapDeviceName : T("device.sys_label");
        string line = IsFollowingDefault() ? F("src.default_fmt", devName) : devName;
        return (devStats, line,
            devStats.HasAudio ? T("status.buffering") : T("status.standby"),
            devStats.HasAudio ? "@success" : "@accent", true);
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

    // Pure native SonicRoute card (omits style background so UiPrimitives.DrawCard renders the exact host surface).
    static object NativeCard(List<(object Node, int Height)> rows, int padding = 14, int gap = 10)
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

    string PrimarySaveLabel() =>
        replaySeconds >= 60 && replaySeconds % 60 == 0
            ? F("btn.save_min", replaySeconds / 60)
            : F("btn.save_sec", replaySeconds);

    string DurationSegmentLabel(int sec) => sec switch
    {
        15 => "15s",
        30 => "30s",
        60 => "60s",
        120 => "2m",
        300 => "5m",
        _ => $"{sec}s"
    };

    static int ParseDurationSegment(string val) => val switch
    {
        "15s" => 15,
        "60s" => 60,
        "2m" or "120s" => 120,
        "5m" or "300s" => 300,
        _ => 30
    };

    string FormatStatsLine(TrackStats stats) =>
        $"{stats.AudibleSeconds:F1}s / {replaySeconds}s · {WavStorage.FormatBytes(TotalRamBytes())}";

    object HeroCard(TrackStats stats, string sourceLine, string statusLabel, string statusColor)
    {
        string statsText = FormatStatsLine(stats);
        string[] durOpts = ["15s", "30s", "60s", "2m", "5m"];

        var rows = new List<(object, int)>
        {
            // Clean 1-line active source + live stats readout
            (J(("type", "row"), ("height", 22), ("gap", 8), ("align", "center"), ("children", new object[]
            {
                J(("type", "text"), ("id", "status_dot"), ("$bind", "status_text"), ("text", statusLabel),
                    ("width", 68), ("height", 22), ("style", J(("fontSize", 12), ("fontWeight", 600), ("color", statusColor)))),
                J(("type", "text"), ("text", sourceLine), ("weight", 1), ("height", 22),
                    ("style", J(("fontSize", 13), ("fontWeight", 500)))),
                J(("type", "text"), ("id", "stats_text"), ("$bind", "stats_text"), ("text", statsText),
                    ("width", 142), ("height", 22), ("align", "right"), ("tabular-nums", true),
                    ("style", J(("fontSize", 12), ("color", "@text.secondary"))))
            })), 22),

            // Single sleek buffer fill bar
            (J(("type", "progress"), ("id", "fill_bar"), ("$bind", "fill_pct"), ("min", 0), ("max", 100),
                ("height", 8), ("style", J(("accent", "@accent")))), 8),

            // Big primary Save + Pause + Clear icon button
            (J(("type", "row"), ("height", 38), ("gap", 8), ("children", new object[]
            {
                J(("type", "accent_button"), ("id", "save_primary"), ("icon", "History"),
                    ("text", savingBusy ? T("btn.saving") : PrimarySaveLabel()),
                    ("onClick", "save_primary"), ("weight", 1), ("height", 38), ("disabled", savingBusy)),
                J(("type", "secondary_button"), ("id", "pause_toggle"), ("icon", paused ? "Play" : "Pause"),
                    ("text", paused ? T("btn.resume") : T("btn.pause")),
                    ("onClick", "pause_toggle"), ("width", 88), ("height", 38)),
                J(("type", "icon_button"), ("id", "clear_buf"), ("icon", "Reset"),
                    ("text", T("tip.clear")), ("tooltip", T("tip.clear")),
                    ("onClick", "clear_buf"), ("width", 38), ("height", 38))
            })), 38),

            // Unified replay length selector right below Save
            (J(("type", "row"), ("height", 30), ("gap", 10), ("align", "center"), ("children", new object[]
            {
                J(("type", "text"), ("text", T("label.duration")), ("width", 62), ("height", 30),
                    ("style", J(("fontSize", 12.5), ("color", "@text.secondary")))),
                J(("type", "segmented"), ("id", "replay_sec"), ("weight", 1), ("height", 30),
                    ("$bind", "replay_sec"), ("options", durOpts), ("onChange", "replay_sec"))
            })), 30)
        };

        return NativeCard(rows);
    }

    object SetupCard(double nowMs)
    {
        var hotkeyStyle = J(
            ("background", "@surface.bg"),
            ("border", hotkeyConflict || hotkeyHintKey.Length > 0 ? "@fail" : "@border"),
            ("stroke", 1),
            ("radius", 6),
            ("color", hotkeyCombo.Length > 0 ? "@accent" : "@text.secondary"),
            ("fontSize", 12.5),
            ("fontWeight", hotkeyCombo.Length > 0 ? 600 : 400),
            ("hover", J(("background", "@nav.hover"), ("border", "@accent"))));

        var rows = new List<(object, int)>
        {
            // Row 1: Playback device picker + Routed-only toggle
            (J(("type", "row"), ("height", 32), ("gap", 8), ("align", "center"), ("children", new object[]
            {
                J(("type", "text"), ("text", T("label.source")), ("width", 62), ("height", 32),
                    ("style", J(("fontSize", 12.5), ("color", "@text.secondary")))),
                J(("type", "device_picker"), ("id", "device_pick"), ("flow", "render"),
                    ("includeDefault", true), ("weight", 1), ("height", 32), ("disabled", routedOnly),
                    ("value", selectedDeviceId), ("onChange", "device_pick")),
                J(("type", "secondary_button"), ("id", "routed_only"), ("text", T("btn.routed_only")),
                    ("tooltip", T("tip.routed_only")), ("selected", routedOnly),
                    ("onClick", "routed_only"), ("width", 96), ("height", 32))
            })), 32),

            // Row 2: Global hotkey pill + clear
            (J(("type", "row"), ("height", 32), ("gap", 8), ("align", "center"), ("children", new object[]
            {
                J(("type", "text"), ("text", T("label.hotkey")), ("width", 62), ("height", 32),
                    ("style", J(("fontSize", 12.5), ("color", "@text.secondary")))),
                hotkeyCombo.Length > 0
                    ? J(("type", "hotkey_recorder"), ("id", "hotkey_bind"), ("weight", 1), ("height", 32),
                        ("align", "center"), ("value", hotkeyCombo), ("onChange", "hotkey_bind"), ("style", hotkeyStyle))
                    : J(("type", "hotkey_recorder"), ("id", "hotkey_bind"), ("weight", 1), ("height", 32),
                        ("align", "center"), ("text", T("hotkey.unbound")), ("value", ""), ("onChange", "hotkey_bind"), ("style", hotkeyStyle)),
                J(("type", "icon_button"), ("id", "hotkey_clear"), ("icon", "Close"),
                    ("text", T("tip.hotkey_clear")), ("tooltip", T("tip.hotkey_clear")),
                    ("onClick", "hotkey_clear"), ("width", 32), ("height", 32), ("disabled", hotkeyCombo.Length == 0))
            })), 32),

            // Row 3: Save folder picker + open folder
            (J(("type", "row"), ("height", 32), ("gap", 8), ("align", "center"), ("children", new object[]
            {
                J(("type", "text"), ("text", T("label.folder")), ("width", 62), ("height", 32),
                    ("style", J(("fontSize", 12.5), ("color", "@text.secondary")))),
                J(("type", "folder_picker"), ("id", "save_folder"), ("weight", 1), ("height", 32),
                    ("value", EffectiveSaveFolder()), ("onChange", "save_folder")),
                J(("type", "icon_button"), ("id", "open_folder"), ("icon", "File"),
                    ("text", T("tip.open_folder")), ("tooltip", T("tip.open_folder")),
                    ("onClick", "open_folder"), ("width", 32), ("height", 32))
            })), 32)
        };

        // Only show hotkey feedback line when there's a conflict or invalid bare key
        string hkWarn = hotkeyHintKey.Length > 0 ? T(hotkeyHintKey) : hotkeyConflict ? T("hotkey.conflict") : "";
        if (hkWarn.Length > 0)
        {
            rows.Add((J(("type", "text"), ("height", 18), ("text", hkWarn),
                ("style", J(("fontSize", 12), ("color", "@fail")))), 18));
        }

        // Routed isolated tracks (appear automatically only when apps are forwarded or in 90s rescue window)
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
                    : F("routed.live_fmt", tr.Label, ts.AudibleSeconds);
                rows.Add((J(("type", "row"), ("height", 28), ("gap", 8), ("align", "center"), ("children", new object[]
                {
                    J(("type", "icon"), ("icon", "Apps"), ("width", 14), ("height", 14),
                        ("style", J(("color", tr.IsClosed ? "@text.secondary" : "@accent")))),
                    J(("type", "text"), ("text", label), ("weight", 1), ("height", 28),
                        ("style", J(("fontSize", 12.5), ("color", tr.IsClosed ? "@text.secondary" : "@text.primary")))),
                    J(("type", "secondary_button"), ("id", $"save_track_{i}"),
                        ("text", tr.IsClosed ? T("routed.rescue") : T("routed.save")),
                        ("onClick", $"save_track_{i}"), ("width", 64), ("height", 26), ("disabled", savingBusy || !ts.HasAudio))
                })), 28));
            }

            if (routedTracks.Count >= 2)
            {
                string[] multiOpts = [T("multi.mix"), T("multi.separate")];
                rows.Add((J(("type", "row"), ("height", 28), ("gap", 10), ("align", "center"), ("children", new object[]
                {
                    J(("type", "text"), ("text", T("multi.label")), ("width", 74), ("height", 28),
                        ("style", J(("fontSize", 12), ("color", "@text.secondary")))),
                    J(("type", "segmented"), ("id", "multi_mode"), ("weight", 1), ("height", 28),
                        ("$bind", "multi_mode"), ("options", multiOpts), ("onChange", "multi_mode"))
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
            (J(("type", "row"), ("height", 26), ("gap", 8), ("align", "center"), ("children", new object[]
            {
                J(("type", "text"), ("text", headerTitle), ("weight", 1), ("height", 26),
                    ("style", J(("fontSize", 14), ("fontWeight", 600)))),
                J(("type", "secondary_button"), ("id", "clips_open_folder"), ("text", T("clips.open_folder")),
                    ("onClick", "open_folder"), ("width", 82), ("height", 26))
            })), 26)
        };

        if (clips.Count == 0)
        {
            rows.Add((J(("type", "text"), ("height", 20), ("text", T("clips.empty")),
                ("style", J(("fontSize", 12), ("color", "@text.secondary")))), 20));
            return NativeCard(rows);
        }

        int count = Math.Min(clips.Count, MaxDisplayedClips);
        for (int i = 0; i < count; i++)
        {
            var c = clips[i];
            bool isPlaying = string.Equals(playingId, c.Id, StringComparison.Ordinal);
            string timeText = DateTimeOffset.FromUnixTimeMilliseconds(c.CreatedUnixMs).ToLocalTime().ToString("HH:mm:ss", CultureInfo.InvariantCulture);
            string title = Path.GetFileNameWithoutExtension(c.FileName);
            string meta = $"{timeText} · {c.DurationSec:F1}s · {WavStorage.FormatBytes(c.SizeBytes)}";

            rows.Add((J(("type", "row"), ("height", 38), ("gap", 6), ("align", "center"), ("children", new object[]
            {
                J(("type", "icon_button"), ("id", $"clip_play_{i}"), ("icon", isPlaying ? "Pause" : "Play"),
                    ("text", isPlaying ? T("clips.stop_tip") : T("clips.play_tip")),
                    ("tooltip", isPlaying ? T("clips.stop_tip") : T("clips.play_tip")),
                    ("selected", isPlaying), ("onClick", $"clip_play_{i}"), ("width", 30), ("height", 30)),
                J(("type", "column"), ("weight", 1), ("height", 38), ("gap", 2), ("children", new object[]
                {
                    J(("type", "text"), ("text", title), ("height", 19), ("style", J(("fontSize", 12.5), ("fontWeight", 500)))),
                    J(("type", "text"), ("text", meta), ("height", 16), ("tabular-nums", true),
                        ("style", J(("fontSize", 11.5), ("color", "@text.secondary"))))
                })),
                J(("type", "secondary_button"), ("id", $"clip_reveal_{i}"), ("text", T("clips.locate")),
                    ("onClick", $"clip_reveal_{i}"), ("width", 54), ("height", 28)),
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

    object MorePanel()
    {
        string[] fmtOpts = [T("format.stereo"), T("format.mono")];
        string[] retOpts = [T("ret.off"), T("ret.50"), T("ret.100")];

        var items = new object[]
        {
            J(("type", "toggle"), ("id", "trim_silence"), ("text", T("opt.trim")), ("height", 30),
                ("$bind", "trim_silence"), ("onChange", "trim_silence")),
            J(("type", "toggle"), ("id", "osd_notify"), ("text", T("opt.osd")), ("height", 30),
                ("$bind", "osd_notify"), ("onChange", "osd_notify")),
            J(("type", "row"), ("height", 28), ("gap", 10), ("align", "center"), ("children", new object[]
            {
                J(("type", "text"), ("text", T("opt.format")), ("width", 68), ("height", 28),
                    ("style", J(("fontSize", 12.5), ("color", "@text.secondary")))),
                J(("type", "segmented"), ("id", "wav_format"), ("weight", 1), ("height", 28),
                    ("$bind", "wav_format"), ("options", fmtOpts), ("onChange", "wav_format"))
            })),
            J(("type", "row"), ("height", 28), ("gap", 10), ("align", "center"), ("children", new object[]
            {
                J(("type", "text"), ("text", T("opt.retention")), ("width", 68), ("height", 28),
                    ("style", J(("fontSize", 12.5), ("color", "@text.secondary")))),
                J(("type", "segmented"), ("id", "retention"), ("weight", 1), ("height", 28),
                    ("$bind", "retention"), ("options", retOpts), ("onChange", "retention"))
            })),
            J(("type", "text"), ("autoHeight", true), ("wrap", true), ("text", T("opt.privacy")),
                ("style", J(("fontSize", 11.5), ("color", "@text.secondary"))))
        };

        return J(
            ("type", "collapsible"),
            ("id", "more_panel"),
            ("title", T("more.title")),
            ("icon", "Settings"),
            ("padding", 12),
            ("gap", 8),
            ("$bind", "more_open"),
            ("onChange", "more_open"),
            ("children", items));
    }

    string MultiLabel(string mode) => mode == "separate" ? T("multi.separate") : T("multi.mix");
    string RetentionLabel() => retentionLimit switch { 50 => T("ret.50"), 100 => T("ret.100"), _ => T("ret.off") };
    string TraySaveLabel() => F("tray.save", replaySeconds);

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
                J(("label", T("tray.clear")), ("value", "clear_buf"), ("icon", "Reset")),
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

    async Task View()
    {
        double nowMs = MonoClock.NowMs;
        var (stats, sourceLine, statusLabel, statusColor, isLive) = ComputeOverview(nowMs);
        double fillPct = Math.Clamp(Math.Round(stats.AudibleSeconds / replaySeconds * 100.0, 1), 0, 100);
        string statsText = FormatStatsLine(stats);

        var nodes = new List<object>
        {
            J(("type", "text"), ("text", T("title")), ("height", 30),
                ("style", J(("fontSize", 21), ("fontWeight", 650)))),
            HeroCard(stats, sourceLine, statusLabel, statusColor)
        };

        if (statusText.Length > 0)
        {
            nodes.Add(J(("type", "text"), ("text", statusText), ("wrap", true), ("autoHeight", true),
                ("style", J(("color", statusFailed ? "@fail" : "@text.secondary"), ("fontSize", 12)))));
        }

        nodes.Add(SetupCard(nowMs));
        nodes.Add(ClipsCard());
        nodes.Add(MorePanel());

        lastPatchedFill = fillPct;
        lastPatchedStats = statsText;
        lastPatchedStatus = statusLabel;

        var state = J(
            ("status_text", statusLabel),
            ("fill_pct", fillPct),
            ("stats_text", statsText),
            ("replay_sec", DurationSegmentLabel(replaySeconds)),
            ("multi_mode", MultiLabel(multiTrackMode)),
            ("wav_format", mono ? T("format.mono") : T("format.stereo")),
            ("trim_silence", trimSilence),
            ("osd_notify", osdNotify),
            ("retention", RetentionLabel()),
            ("more_open", moreExpanded));

        var ui = J(
            ("slot", "main.sidebar"),
            ("title", T("title")),
            ("titles", J(("zh-CN", "音频时光机"), ("zh-TW", "音訊時光機"), ("en-US", "Audio Replay"))),
            ("nav", J(("icon", "History"))),
            ("state", state),
            ("root", J(("type", "scroll"), ("padding", 16), ("gap", 12), ("children", nodes))));

        await Send(J(("type", "ui.set_view"), ("id", ViewId), ("ui", ui)));
        await UpdateNavBadge(isLive);
        await SyncTrayMenu(fullRebuild: false);
    }

    async Task PatchLiveTelemetry()
    {
        if (suspended) return;
        double nowMs = MonoClock.NowMs;
        var (stats, _, statusLabel, _, isLive) = ComputeOverview(nowMs);
        double fillPct = Math.Clamp(Math.Round(stats.AudibleSeconds / replaySeconds * 100.0, 1), 0, 100);
        string statsText = FormatStatsLine(stats);

        if (Math.Abs(fillPct - lastPatchedFill) < 0.2 &&
            statsText == lastPatchedStats &&
            statusLabel == lastPatchedStatus)
        {
            return;
        }
        lastPatchedFill = fillPct;
        lastPatchedStats = statsText;
        lastPatchedStatus = statusLabel;

        await Send(J(
            ("type", "ui.patch_state"),
            ("id", ViewId),
            ("ui", J(
                ("status_text", statusLabel),
                ("fill_pct", fillPct),
                ("stats_text", statsText)))));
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
            SetStatus(msg, failed: false);
            await FinishEmptySaveAsync(msg, showOsd, actionReplyId);
            return;
        }

        savingBusy = true;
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
        if (routedOnly) return multiTrackMode == "separate" ? "routed_separate" : "routed_mix";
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
        await View();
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
            SetStatus(summary, failed: false);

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
        }
        else
        {
            string msg = errorCode switch
            {
                "empty" => F("msg.empty_silence", requestedSec),
                "disk_low" => T("err.disk_low"),
                "folder_unwritable" => T("err.folder_unwritable"),
                _ => T("err.io_error")
            };
            bool failed = errorCode != "empty";
            SetStatus(msg, failed: failed);
            if (actionReplyId != null)
                await Send(J(("type", "result"), ("id", actionReplyId), ("ok", false), ("text", msg)));
            if (showOsd && osdNotify) await SendOsd(msg);
        }
        await View();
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

    async Task HandleTapOpen(JsonElement j)
    {
        string stream = Wire.Str(j, "stream"), map = Wire.Str(j, "map"), sig = Wire.Str(j, "signal");
        if (pendingTapRequest == null || stream.Length == 0 || map.Length == 0 || sig.Length == 0) return;
        pendingTapOpened++;
        openingTap = (stream, map, sig);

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
                        await View();
                    }
                });
                wake.Set();
            });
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
            await View();
            return;
        }
        tapRetryCount = 0;
        tapRetryAt = 0;
        await View();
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
            label = kind == "external" ? "External" : src.Length > 0 ? src : "Routed";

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
            await View();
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
            if (!routedOnly && !HasLiveRoutedTracks())
                autoTapResumeAtMs = MonoClock.NowMs + 1500.0;
            await View();
            return;
        }

        if (stream == activeTapStream)
        {
            StopActiveTapOnly();
            if (pendingTapRequest == null && ShouldTapDevice(MonoClock.NowMs))
                tapRetryAt = Environment.TickCount64 + 600;
            await View();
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
            SetStatus(F("msg.deleted", clip.FileName));
            await View();
            return;
        }

        if (kind == "rename")
        {
            string inputName = Wire.Str(j, "text");
            if (!WavStorage.IsSafeClipFileName(inputName, out string cleanStem))
            {
                SetStatus(T("err.invalid_name"), failed: true);
                await View();
                return;
            }
            string newFileName = cleanStem + ".wav";
            string? folder = Path.GetDirectoryName(clip.FullPath);
            if (string.IsNullOrEmpty(folder) || !File.Exists(clip.FullPath))
            {
                SetStatus(T("err.file_missing"), failed: true);
                await View();
                return;
            }
            string newPath = Path.Combine(folder, newFileName);
            if (string.Equals(clip.FullPath, newPath, StringComparison.OrdinalIgnoreCase)) return;
            if (File.Exists(newPath))
            {
                SetStatus(T("err.name_exists"), failed: true);
                await View();
                return;
            }
            try
            {
                if (preview.PlayingClipId == clip.Id) preview.Stop();
                File.Move(clip.FullPath, newPath);
                clips[idx] = clip with { FileName = newFileName, FullPath = newPath };
                WavStorage.SaveHistory(dataDir, clips);
                SetStatus(F("msg.renamed", newFileName));
            }
            catch
            {
                SetStatus(T("err.io_error"), failed: true);
            }
            await View();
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
                await TogglePauseAsync();
                break;
            case "clear_buf":
                ClearAllBuffers();
                SetStatus(T("msg.cleared"));
                if (osdNotify) await SendOsd(T("msg.cleared"));
                await View();
                break;
        }
    }

    async Task TogglePauseAsync()
    {
        paused = !paused;
        SaveSettings();
        await SyncRoutedFlowAsync();
        await ReconcileTapAsync();
        await SyncTrayMenu(fullRebuild: true);
        await View();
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
                case "replay_sec":
                    int nextSec = ParseDurationSegment(val);
                    if (nextSec != replaySeconds)
                    {
                        replaySeconds = nextSec;
                        deviceTrack.SetWindowSeconds(replaySeconds);
                        foreach (var tr in routedTracks) tr.SetWindowSeconds(replaySeconds);
                        SaveSettings();
                        await SyncTrayMenu(fullRebuild: false);
                        await View();
                    }
                    return;

                case "device_pick":
                    if (!string.IsNullOrWhiteSpace(val) && !string.Equals(val, selectedDeviceId, StringComparison.OrdinalIgnoreCase))
                    {
                        selectedDeviceId = val;
                        SaveSettings();
                        await ReconcileTapAsync(forceReconnect: true);
                        await View();
                    }
                    return;

                case "multi_mode":
                    string nextMulti = val == T("multi.separate") ? "separate" : "mix";
                    if (nextMulti != multiTrackMode)
                    {
                        multiTrackMode = nextMulti;
                        SaveSettings();
                        await View();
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
                    await View();
                    return;

                case "save_folder":
                    if (!string.IsNullOrWhiteSpace(val))
                    {
                        customSaveFolder = val.Trim();
                        SaveSettings();
                        await View();
                    }
                    return;

                case "wav_format":
                    bool nextMono = val == T("format.mono");
                    if (nextMono != mono)
                    {
                        mono = nextMono;
                        SaveSettings();
                        await View();
                    }
                    return;

                case "trim_silence":
                    trimSilence = val is "true" or "True" or "1";
                    SaveSettings();
                    return;

                case "osd_notify":
                    osdNotify = val is "true" or "True" or "1";
                    SaveSettings();
                    return;

                case "retention":
                    retentionLimit = val == T("ret.50") ? 50 : val == T("ret.100") ? 100 : 0;
                    SaveSettings();
                    return;

                case "more_open":
                case "@collapse":
                    moreExpanded = val is "true" or "True" or "1";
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
            case "pause_toggle":
                await TogglePauseAsync();
                return;
            case "clear_buf":
                ClearAllBuffers();
                SetStatus(T("msg.cleared"));
                await View();
                return;
            case "routed_only":
                routedOnly = !routedOnly;
                autoTapResumeAtMs = 0;
                SaveSettings();
                await ReconcileTapAsync();
                await View();
                return;
            case "hotkey_clear":
                hotkeyCombo = "";
                hotkeyHintKey = "";
                SaveSettings();
                await SyncHotkeyAsync();
                await View();
                return;
            case "open_folder":
            case "clips_open_folder":
                string folder = EffectiveSaveFolder();
                try { Directory.CreateDirectory(folder); } catch { }
                if (!NativeShell.OpenFolder(folder))
                {
                    SetStatus(T("err.folder_unwritable"), failed: true);
                    await View();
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
                onError: _ => { callbacks.Enqueue(() => { SetStatus(T("err.preview_fail"), failed: true); return View(); }); wake.Set(); });
            if (!started) SetStatus(T("err.preview_fail"), failed: true);
            await View();
            return;
        }

        if (node.StartsWith("clip_reveal_", StringComparison.Ordinal) &&
            int.TryParse(node.AsSpan(12), out int revIdx) && revIdx >= 0 && revIdx < clips.Count)
        {
            var clip = clips[revIdx];
            if (!NativeShell.RevealFile(clip.FullPath))
            {
                SetStatus(T("err.file_missing"), failed: true);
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
                                    SetStatus(T("err.checking"));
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
                                SetStatus(tapSupported ? "" : T("err.unsupported"), failed: !tapSupported);
                                await SyncHotkeyAsync();
                                await SyncTrayMenu(fullRebuild: true);
                                await ReconcileTapAsync();
                                await View();
                                break;

                            case "hotkeys.result" when registered && Wire.Str(j, "id") == HotkeyId:
                                bool hkOk = j.TryGetProperty("ok", out var hkOkEl) && hkOkEl.ValueKind == JsonValueKind.True;
                                hotkeyActive = hkOk && hotkeyCombo.Length > 0;
                                hotkeyConflict = !hkOk && hotkeyCombo.Length > 0;
                                await View();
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
                    SetStatus(T("err.unsupported"), failed: true);
                    await View();
                }

                if (pendingTapRequest != null && now - pendingTapAt > 5000)
                {
                    StopTapLocal();
                    if (++tapRetryCount <= 3) tapRetryAt = now + 1000;
                    await View();
                }

                long dueDev = Interlocked.Read(ref deviceChangeDueAt);
                if (dueDev > 0 && now >= dueDev)
                {
                    Interlocked.Exchange(ref deviceChangeDueAt, 0);
                    if (registered)
                    {
                        await ReconcileTapAsync();
                        await View();
                    }
                }

                if (tapRetryAt > 0 && now >= tapRetryAt)
                {
                    tapRetryAt = 0;
                    if (registered)
                    {
                        await ReconcileTapAsync(forceReconnect: true);
                        await View();
                    }
                }

                if (autoTapResumeAtMs > 0 && nowMs >= autoTapResumeAtMs)
                {
                    autoTapResumeAtMs = 0;
                    if (registered)
                    {
                        await ReconcileTapAsync();
                        await View();
                    }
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
