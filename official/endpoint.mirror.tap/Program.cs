using System.Globalization;
using System.IO.MemoryMappedFiles;
using System.IO.Pipes;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;

internal static class Strings
{
    internal enum Lang { ZhCn, ZhTw, EnUs }

    internal static Lang Parse(string? code)
    {
        if (string.IsNullOrWhiteSpace(code)) return Lang.ZhCn;
        if (code.StartsWith("zh-TW", StringComparison.OrdinalIgnoreCase) ||
            code.StartsWith("zh-HK", StringComparison.OrdinalIgnoreCase) ||
            code.StartsWith("zh-Hant", StringComparison.OrdinalIgnoreCase)) return Lang.ZhTw;
        if (code.StartsWith("zh", StringComparison.OrdinalIgnoreCase)) return Lang.ZhCn;
        return Lang.EnUs;
    }

    internal static string T(Lang lang, string key) => (lang, key) switch
    {
        (Lang.ZhCn, "title") => "设备跟播",
        (Lang.ZhTw, "title") => "裝置跟播",
        (Lang.EnUs, "title") => "Endpoint Mirror",

        (Lang.ZhCn, "source") => "原播放设备",
        (Lang.ZhTw, "source") => "原播放裝置",
        (Lang.EnUs, "source") => "Source playback device",

        (Lang.ZhCn, "dest") => "跟播设备",
        (Lang.ZhTw, "dest") => "跟播裝置",
        (Lang.EnUs, "dest") => "Mirror output device",

        (Lang.ZhCn, "role.src") => "来源",
        (Lang.ZhTw, "role.src") => "來源",
        (Lang.EnUs, "role.src") => "Source",

        (Lang.ZhCn, "role.dst") => "目标",
        (Lang.ZhTw, "role.dst") => "目標",
        (Lang.EnUs, "role.dst") => "Target",

        (Lang.ZhCn, "flow.hint") => "将原设备的声音实时复制到",
        (Lang.ZhTw, "flow.hint") => "將原裝置的聲音即時複製到",
        (Lang.EnUs, "flow.hint") => "Copy playback audio in real time to",

        (Lang.ZhCn, "pick") => "请选择播放设备",
        (Lang.ZhTw, "pick") => "請選擇播放裝置",
        (Lang.EnUs, "pick") => "Select a playback device",

        (Lang.ZhCn, "swap") => "交换设备",
        (Lang.ZhTw, "swap") => "交換裝置",
        (Lang.EnUs, "swap") => "Swap",

        (Lang.ZhCn, "start") => "开始跟播",
        (Lang.ZhTw, "start") => "開始跟播",
        (Lang.EnUs, "start") => "Start mirroring",

        (Lang.ZhCn, "stop") => "停止跟播",
        (Lang.ZhTw, "stop") => "停止跟播",
        (Lang.EnUs, "stop") => "Stop mirroring",

        (Lang.ZhCn, "refresh") => "刷新状态",
        (Lang.ZhTw, "refresh") => "重新整理",
        (Lang.EnUs, "refresh") => "Refresh",

        (Lang.ZhCn, "help.show") => "使用说明",
        (Lang.ZhTw, "help.show") => "使用說明",
        (Lang.EnUs, "help.show") => "Guide",

        (Lang.ZhCn, "help.hide") => "收起说明",
        (Lang.ZhTw, "help.hide") => "收合說明",
        (Lang.EnUs, "help.hide") => "Hide guide",

        (Lang.ZhCn, "help.body") => "通过 SonicRoute 宿主端点环回取流，以 WASAPI 共享模式输出到跟播设备。不改变系统默认设备或应用路由，不录音、不联网；关闭窗口后可继续在后台运行，停用插件或退出 SonicRoute 即停止。",
        (Lang.ZhTw, "help.body") => "透過 SonicRoute 宿主端點環回取流，以 WASAPI 共用模式輸出至跟播裝置。不改變系統預設裝置或應用程式路由，不錄音、不聯網；關閉視窗後可繼續在背景執行，停用外掛或結束 SonicRoute 即停止。",
        (Lang.EnUs, "help.body") => "Captures audio via SonicRoute endpoint loopback and plays it to the mirror device in WASAPI shared mode without changing defaults or app routes. Runs offline in the background after closing the window, and stops when disabled or SonicRoute exits.",

        (Lang.ZhCn, "controls.title") => "跟播输出设置",
        (Lang.ZhTw, "controls.title") => "跟播輸出設定",
        (Lang.EnUs, "controls.title") => "Mirror Output",

        (Lang.ZhCn, "mute") => "静音",
        (Lang.ZhTw, "mute") => "靜音",
        (Lang.EnUs, "mute") => "Mute",

        (Lang.ZhCn, "unmute") => "取消静音",
        (Lang.ZhTw, "unmute") => "取消靜音",
        (Lang.EnUs, "unmute") => "Unmute",

        (Lang.ZhCn, "muted") => "已静音",
        (Lang.ZhTw, "muted") => "已靜音",
        (Lang.EnUs, "muted") => "Muted",

        (Lang.ZhCn, "reset") => "100%",
        (Lang.ZhTw, "reset") => "100%",
        (Lang.EnUs, "reset") => "100%",

        (Lang.ZhCn, "buffer") => "缓冲模式",
        (Lang.ZhTw, "buffer") => "緩衝模式",
        (Lang.EnUs, "buffer") => "Buffer",

        (Lang.ZhCn, "preset.low") => "低延迟",
        (Lang.ZhTw, "preset.low") => "低延遲",
        (Lang.EnUs, "preset.low") => "Low latency",

        (Lang.ZhCn, "preset.balanced") => "平衡",
        (Lang.ZhTw, "preset.balanced") => "平衡",
        (Lang.EnUs, "preset.balanced") => "Balanced",

        (Lang.ZhCn, "preset.stable") => "稳定",
        (Lang.ZhTw, "preset.stable") => "穩定",
        (Lang.EnUs, "preset.stable") => "Stable",

        (Lang.ZhCn, "badge.idle") => "未开启",
        (Lang.ZhTw, "badge.idle") => "未開啟",
        (Lang.EnUs, "badge.idle") => "Stopped",

        (Lang.ZhCn, "badge.connecting") => "正在连接",
        (Lang.ZhTw, "badge.connecting") => "正在連線",
        (Lang.EnUs, "badge.connecting") => "Connecting",

        (Lang.ZhCn, "badge.waiting") => "已连接 · 等待音频",
        (Lang.ZhTw, "badge.waiting") => "已連線 · 等待音訊",
        (Lang.EnUs, "badge.waiting") => "Connected · Waiting",

        (Lang.ZhCn, "badge.live") => "跟播已连接",
        (Lang.ZhTw, "badge.live") => "跟播已連線",
        (Lang.EnUs, "badge.live") => "Mirroring",

        (Lang.ZhCn, "badge.check") => "需要检查",
        (Lang.ZhTw, "badge.check") => "需要檢查",
        (Lang.EnUs, "badge.check") => "Check status",

        (Lang.ZhCn, "dev.disconnected") => "已断开 · ",
        (Lang.ZhTw, "dev.disconnected") => "已中斷 · ",
        (Lang.EnUs, "dev.disconnected") => "Disconnected · ",

        (Lang.ZhCn, "dev.unavailable") => "所选设备不可用",
        (Lang.ZhTw, "dev.unavailable") => "所選裝置不可用",
        (Lang.EnUs, "dev.unavailable") => "Selected device unavailable",

        (Lang.ZhCn, "err.same") => "请选择两台不同的播放设备",
        (Lang.ZhTw, "err.same") => "請選擇兩台不同的播放裝置",
        (Lang.EnUs, "err.same") => "Select two different playback devices",

        (Lang.ZhCn, "err.checking") => "正在核对宿主支持",
        (Lang.ZhTw, "err.checking") => "正在核對宿主支援",
        (Lang.EnUs, "err.checking") => "Checking host capabilities",

        (Lang.ZhCn, "err.unsupported") => "当前宿主不支持后台端点采集，请升级至 SonicRoute 2.20+",
        (Lang.ZhTw, "err.unsupported") => "目前宿主不支援背景端點擷取，請升級至 SonicRoute 2.20+",
        (Lang.EnUs, "err.unsupported") => "Host does not support background endpoint tap (requires SonicRoute 2.20+)",

        (Lang.ZhCn, "err.wrong_source") => "启动失败 · 宿主返回的音频流不是所选原播放设备",
        (Lang.ZhTw, "err.wrong_source") => "啟動失敗 · 宿主傳回的音訊串流不是所選原播放裝置",
        (Lang.EnUs, "err.wrong_source") => "Start failed · Host stream does not match the selected source device",

        (Lang.ZhCn, "err.multi_stream") => "启动失败 · 收到多个音频流，请移除手动路由后重试",
        (Lang.ZhTw, "err.multi_stream") => "啟動失敗 · 收到多個音訊串流，請移除手動路由後重試",
        (Lang.EnUs, "err.multi_stream") => "Start failed · Multiple audio streams received; remove manual routes and retry",

        (Lang.ZhCn, "err.tap_denied") => "启动失败 · 宿主未授予后台采集或未打开音频流",
        (Lang.ZhTw, "err.tap_denied") => "啟動失敗 · 宿主未授予背景擷取或未開啟音訊串流",
        (Lang.EnUs, "err.tap_denied") => "Start failed · Background capture not granted or stream could not open",

        (Lang.ZhCn, "err.timeout") => "启动失败 · 等待宿主音频流超时",
        (Lang.ZhTw, "err.timeout") => "啟動失敗 · 等待宿主音訊串流逾時",
        (Lang.EnUs, "err.timeout") => "Start failed · Timed out waiting for host audio stream",

        (Lang.ZhCn, "err.host_closed") => "已停止 · 宿主断开了音频流",
        (Lang.ZhTw, "err.host_closed") => "已停止 · 宿主中斷了音訊串流",
        (Lang.EnUs, "err.host_closed") => "Stopped · Host closed the audio stream",

        (Lang.ZhCn, "err.device_lost") => "已停止 · 所选播放设备已断开",
        (Lang.ZhTw, "err.device_lost") => "已停止 · 所選播放裝置已中斷",
        (Lang.EnUs, "err.device_lost") => "Stopped · Selected playback device disconnected",

        (Lang.ZhCn, "err.device_in_use") => "跟播设备正被其他程序以独占模式占用",
        (Lang.ZhTw, "err.device_in_use") => "跟播裝置正被其他程式以獨佔模式佔用",
        (Lang.EnUs, "err.device_in_use") => "Mirror device is busy in exclusive mode",

        (Lang.ZhCn, "err.save_failed") => "无法保存选择",
        (Lang.ZhTw, "err.save_failed") => "無法儲存選擇",
        (Lang.EnUs, "err.save_failed") => "Failed to save settings",

        (Lang.ZhCn, "msg.waiting_tap") => "正在请求宿主建立后台端点音频流…",
        (Lang.ZhTw, "msg.waiting_tap") => "正在請求宿主建立背景端點音訊串流…",
        (Lang.EnUs, "msg.waiting_tap") => "Requesting host background endpoint stream...",

        (Lang.ZhCn, "msg.changed") => "已更改设备，请重新开始跟播",
        (Lang.ZhTw, "msg.changed") => "已變更裝置，請重新開始跟播",
        (Lang.EnUs, "msg.changed") => "Device changed; click Start mirroring to resume",

        (Lang.ZhCn, "msg.start_fail_prefix") => "启动失败 · ",
        (Lang.ZhTw, "msg.start_fail_prefix") => "啟動失敗 · ",
        (Lang.EnUs, "msg.start_fail_prefix") => "Start failed · ",

        (Lang.ZhCn, "msg.stop_prefix") => "已停止 · ",
        (Lang.ZhTw, "msg.stop_prefix") => "已停止 · ",
        (Lang.EnUs, "msg.stop_prefix") => "Stopped · ",

        (Lang.ZhCn, "telemetry.fmt") => "缓冲 {0:F0} ms · 宿主丢帧 {1} · 重置 {2}",
        (Lang.ZhTw, "telemetry.fmt") => "緩衝 {0:F0} ms · 宿主掉幀 {1} · 重置 {2}",
        (Lang.EnUs, "telemetry.fmt") => "Buffer {0:F0} ms · Host drops {1} · Resets {2}",

        _ => key
    };

    internal static string FriendlyError(Lang lang, Exception ex)
    {
        if (ex is COMException com)
        {
            if (com.HResult == CoreAudio.AudclntDeviceInvalidated) return T(lang, "err.device_lost");
            if (com.HResult == CoreAudio.AudclntDeviceInUse) return T(lang, "err.device_in_use");
        }
        return ex.Message;
    }
}

internal sealed unsafe class Ring
{
    internal const int Capacity = 8192, Header = 192, Bytes = Header + Capacity * 8;

    internal static int Drain(byte* ptr, float[] scratch, out bool backlog, out long hostDrops, out bool hostSilent)
    {
        if (*(uint*)ptr != 0x31525253 || *(uint*)(ptr + 4) != Capacity)
            throw new IOException("Host audio ring header mismatch");

        uint extFlags = Volatile.Read(ref *(uint*)(ptr + 8));
        if ((extFlags & 1u) != 0)
        {
            hostDrops = Volatile.Read(ref *(long*)(ptr + 72));
            hostSilent = (Volatile.Read(ref *(uint*)(ptr + 88)) & 1u) != 0;
        }
        else
        {
            hostDrops = 0;
            hostSilent = false;
        }

        long r = Volatile.Read(ref *(long*)(ptr + 128));
        long w = Volatile.Read(ref *(long*)(ptr + 64));
        if (r < 0 || w < r || w - r > Capacity)
            throw new IOException("Host audio ring cursor out of range");

        int frames = (int)(w - r);
        backlog = frames >= 7680;
        if (frames == 0) return 0;

        float* ringBase = (float*)(ptr + Header);
        int start = (int)r & (Capacity - 1);
        int first = Math.Min(frames, Capacity - start);
        int second = frames - first;

        SanitizeCopy(new ReadOnlySpan<float>(ringBase + start * 2, first * 2), scratch.AsSpan(0, first * 2));
        if (second > 0)
            SanitizeCopy(new ReadOnlySpan<float>(ringBase, second * 2), scratch.AsSpan(first * 2, second * 2));

        Volatile.Write(ref *(long*)(ptr + 128), w);
        return frames * 2;
    }

    static void SanitizeCopy(ReadOnlySpan<float> src, Span<float> dst)
    {
        int i = 0;
        if (Vector.IsHardwareAccelerated && src.Length >= Vector<float>.Count)
        {
            var vMin = new Vector<float>(-1f);
            var vMax = new Vector<float>(1f);
            var vMaxFinite = new Vector<float>(float.MaxValue);
            int limit = src.Length - Vector<float>.Count;
            for (; i <= limit; i += Vector<float>.Count)
            {
                var v = new Vector<float>(src.Slice(i));
                var finite = Vector.LessThanOrEqual(Vector.Abs(v), vMaxFinite);
                var clamped = Vector.Min(Vector.Max(v, vMin), vMax);
                Vector.ConditionalSelect(finite, clamped, Vector<float>.Zero).CopyTo(dst.Slice(i));
            }
        }
        for (; i < src.Length; i++)
        {
            float s = src[i];
            dst[i] = float.IsFinite(s) ? Math.Clamp(s, -1f, 1f) : 0f;
        }
    }
}

internal sealed class Mirror : IDisposable
{
    readonly CancellationTokenSource cancel = new();
    readonly FloatRing ring;
    readonly BufferProfile profile;
    string? source, target;
    NativeOutput? render;
    Exception? fault;
    int received;
    int gainPercent;
    int muted;
    long hostDrops;
    Task? consumer;

    internal Mirror(BufferProfile profile, int initialGainPercent, bool initialMuted)
    {
        this.profile = profile;
        ring = new FloatRing(profile);
        gainPercent = Math.Clamp(initialGainPercent, 0, 200);
        muted = initialMuted ? 1 : 0;
    }

    public bool Received => Volatile.Read(ref received) != 0;
    public double BufferedMs => ring.BufferedMs;
    public float Peak => ring.Peak;
    public long Overflows => ring.Overflows;
    public long HostDrops => Interlocked.Read(ref hostDrops);
    public Exception? Fault => Volatile.Read(ref fault);

    public void SetGain(int percent, bool isMuted)
    {
        Volatile.Write(ref gainPercent, Math.Clamp(percent, 0, 200));
        Volatile.Write(ref muted, isMuted ? 1 : 0);
    }

    float EffectiveGain() => Volatile.Read(ref muted) != 0 ? 0f : Volatile.Read(ref gainPercent) / 100f;

    void Fail(Exception e)
    {
        if (!cancel.IsCancellationRequested) Interlocked.CompareExchange(ref fault, e, null);
    }

    public void Start(string a, string b, string mapName, string signalName)
    {
        if (string.IsNullOrWhiteSpace(a) || string.IsNullOrWhiteSpace(b) || string.Equals(a, b, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Select two different playback devices");

        source = a;
        target = b;
        CheckDevices();

        var map = MemoryMappedFile.OpenExisting(mapName, MemoryMappedFileRights.ReadWrite);
        EventWaitHandle? signal = null;
        MemoryMappedViewAccessor? view = null;
        try
        {
            signal = EventWaitHandle.OpenExisting(signalName);
            view = map.CreateViewAccessor(0, Ring.Bytes, MemoryMappedFileAccess.ReadWrite);
            render = new NativeOutput(target, ring, profile, EffectiveGain, Fail);
            render.Start();
            var signalOwned = signal;
            var viewOwned = view;
            consumer = Task.Factory.StartNew(
                () => ReadRing(map, viewOwned, signalOwned),
                CancellationToken.None,
                TaskCreationOptions.LongRunning,
                TaskScheduler.Default);
        }
        catch
        {
            view?.Dispose();
            signal?.Dispose();
            map.Dispose();
            throw;
        }
    }

    unsafe void ReadRing(MemoryMappedFile map, MemoryMappedViewAccessor view, EventWaitHandle signal)
    {
        using (map) using (view) using (signal)
        try
        {
            byte* ptr = null;
            view.SafeMemoryMappedViewHandle.AcquirePointer(ref ptr);
            try
            {
                var scratch = new float[Ring.Capacity * 2];
                WaitHandle[] wait = [cancel.Token.WaitHandle, signal];
                while (!cancel.IsCancellationRequested)
                {
                    int samples = Ring.Drain(ptr + view.PointerOffset, scratch, out _, out long drops, out _);
                    Interlocked.Exchange(ref hostDrops, drops);
                    if (samples > 0)
                    {
                        ring.Write(scratch.AsSpan(0, samples));
                        Volatile.Write(ref received, 1);
                    }
                    if (WaitHandle.WaitAny(wait, 100) == 0) break;
                }
            }
            finally { view.SafeMemoryMappedViewHandle.ReleasePointer(); }
        }
        catch (Exception e) { Fail(e); }
    }

    public void CheckDevices()
    {
        if (source is null || target is null || !CoreAudio.IsActive(source) || !CoreAudio.IsActive(target))
            throw new IOException("Selected playback device disconnected");
    }

    public void Dispose()
    {
        cancel.Cancel();
        try { consumer?.Wait(350); } catch { }
        try { render?.Dispose(); } catch { }
        cancel.Dispose();
    }
}

internal sealed class App(Stream pipe)
{
    readonly StreamReader input = new(pipe, new UTF8Encoding(false), false, 4096, true);
    readonly StreamWriter output = new(pipe, new UTF8Encoding(false), 4096, true) { AutoFlush = true, NewLine = "\n" };

    string a = "", b = "", dir = "";
    int gainPercent = 100;
    bool muted;
    BufferProfile preset = BufferProfile.Balanced;
    Strings.Lang lang = Strings.Lang.ZhCn;
    bool showHelp;
    bool suspended = true;
    bool tapSupported;
    bool patchNavSupported;
    bool navBadgeLive;

    string statusKey = "";
    string statusDetail = "";
    bool statusFailed;

    Mirror? engine;
    string? request, activeStream;
    long requestAt;
    int opened;
    bool wrongSource;
    (string Stream, string Map, string Signal) opening;
    double lastPatchedPeak = -1;
    string lastPatchedTelemetry = "";
    const string Sink = "tap";

    string T(string key) => Strings.T(lang, key);
    static string Str(JsonElement j, string name) => j.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
    static int IntVal(JsonElement j, string name, int fallback) => j.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out int n) ? n : fallback;
    static bool BoolVal(JsonElement j, string name, bool fallback) => j.TryGetProperty(name, out var v) && v.ValueKind is JsonValueKind.True or JsonValueKind.False ? v.GetBoolean() : fallback;
    static Dictionary<string, object?> J(params (string Key, object? Value)[] fields) => Wire.Object(fields);

    async Task Send(object v) => await output.WriteLineAsync(Wire.Encode(v)).WaitAsync(TimeSpan.FromSeconds(2));

    void SetStatus(string key, string detail = "", bool failed = false)
    {
        statusKey = key;
        statusDetail = detail;
        statusFailed = failed;
    }

    string FormatStatus()
    {
        if (statusKey.Length == 0 && statusDetail.Length == 0) return "";
        string prefix = statusKey.Length > 0 ? T(statusKey) : "";
        return prefix + statusDetail;
    }

    void Load()
    {
        try
        {
            if (dir.Length == 0) return;
            var p = Path.Combine(dir, "selection.json");
            if (!File.Exists(p) || new FileInfo(p).Length > 16384) return;
            using var doc = JsonDocument.Parse(File.ReadAllText(p));
            var root = doc.RootElement;
            a = Str(root, "a");
            b = Str(root, "b");
            gainPercent = Math.Clamp(IntVal(root, "gain", 100), 0, 200);
            muted = BoolVal(root, "muted", false);
            preset = BufferProfile.Parse(Str(root, "preset"));
        }
        catch { a = b = ""; gainPercent = 100; muted = false; preset = BufferProfile.Balanced; }
    }

    bool Save()
    {
        try
        {
            if (dir.Length == 0) return false;
            var p = Path.Combine(dir, "selection.json");
            var payload = Wire.Encode(J(
                ("a", a),
                ("b", b),
                ("gain", gainPercent),
                ("muted", muted),
                ("preset", preset.Id)));
            File.WriteAllText(p + ".tmp", payload);
            File.Move(p + ".tmp", p, true);
            return true;
        }
        catch { return false; }
    }

    (bool Active, string Warning) DeviceHealth(string id)
    {
        if (id.Length == 0) return (false, "");
        try
        {
            var dev = CoreAudio.Describe(id);
            return dev.Active ? (true, "") : (false, T("dev.disconnected") + dev.Name);
        }
        catch { return (false, T("dev.unavailable")); }
    }

    string PresetLabel(BufferProfile p) => p.Id switch
    {
        "low" => T("preset.low"),
        "stable" => T("preset.stable"),
        _ => T("preset.balanced")
    };

    BufferProfile ParsePresetLabel(string text)
    {
        if (text == T("preset.low") || text.Equals("low", StringComparison.OrdinalIgnoreCase)) return BufferProfile.Low;
        if (text == T("preset.stable") || text.Equals("stable", StringComparison.OrdinalIgnoreCase)) return BufferProfile.Stable;
        return BufferProfile.Balanced;
    }

    string FormatTelemetry()
    {
        if (engine is null) return "";
        return string.Format(CultureInfo.InvariantCulture, T("telemetry.fmt"),
            engine.BufferedMs, engine.HostDrops, engine.Overflows);
    }

    object EndpointCard(string id, string title, string picked, string role, string warning)
    {
        bool missing = warning.Length > 0;
        var picker = picked.Length > 0
            ? J(("type", "device_picker"), ("id", id), ("flow", "render"), ("height", 36), ("value", picked), ("onChange", id))
            : J(("type", "device_picker"), ("id", id), ("flow", "render"), ("height", 36), ("text", T("pick")), ("value", ""), ("onChange", id));

        var items = new List<object>
        {
            J(("type", "row"), ("height", 24), ("gap", 9), ("children", new object[]
            {
                J(("type", "icon"), ("icon", "Speaker"), ("width", 18), ("height", 20), ("style", J(("color", "@accent")))),
                J(("type", "text"), ("text", title), ("weight", 1), ("wrap", true), ("style", J(("fontSize", 15), ("fontWeight", 600)))),
                J(("type", "badge"), ("text", role))
            })),
            picker
        };
        if (missing)
            items.Add(J(("type", "text"), ("height", 28), ("text", warning), ("wrap", true), ("style", J(("color", "@fail"), ("fontSize", 12)))));

        return J(
            ("type", "card"),
            ("height", missing ? 132 : 96),
            ("padding", 12),
            ("gap", 8),
            ("style", J(("background", "#26808080"), ("border", "@border"), ("stroke", 1), ("radius", 10), ("clip", true))),
            ("children", items));
    }

    object ControlsCard()
    {
        string gainText = muted ? T("muted") : $"{gainPercent}%";
        var headerChildren = new List<object>
        {
            J(("type", "icon"), ("icon", "Volume"), ("width", 18), ("height", 20), ("style", J(("color", "@accent")))),
            J(("type", "text"), ("text", T("controls.title")), ("weight", 1), ("style", J(("fontSize", 14), ("fontWeight", 600)))),
            J(("type", "text"), ("id", "gain_label"), ("$bind", "gain_label"), ("text", gainText), ("width", 62), ("align", "right"),
                ("tabular-nums", true), ("style", J(("fontSize", 13), ("color", muted ? "@fail" : "@text.secondary")))),
            J(("type", "secondary_button"), ("id", "mute"), ("text", muted ? T("unmute") : T("mute")), ("onClick", "mute"),
                ("selected", muted), ("width", 82), ("height", 28))
        };
        if (gainPercent != 100)
        {
            headerChildren.Add(J(("type", "secondary_button"), ("id", "reset_gain"), ("text", T("reset")), ("onClick", "reset_gain"),
                ("width", 56), ("height", 28)));
        }

        string[] presetLabels = [T("preset.low"), T("preset.balanced"), T("preset.stable")];
        var items = new List<object>
        {
            J(("type", "row"), ("height", 28), ("gap", 8), ("align", "center"), ("children", headerChildren)),
            J(("type", "volume_slider"), ("id", "gain"), ("min", 0), ("max", 200), ("step", 1),
                ("$bind", "gain"), ("peak", "peak"), ("muted", muted), ("height", 28), ("onChange", "gain")),
            J(("type", "row"), ("height", 30), ("gap", 8), ("align", "center"), ("children", new object[]
            {
                J(("type", "text"), ("text", T("buffer")), ("width", 74), ("style", J(("fontSize", 12.5), ("color", "@text.secondary")))),
                J(("type", "segmented"), ("id", "preset"), ("weight", 1), ("height", 30),
                    ("$bind", "preset"), ("options", presetLabels), ("onChange", "preset"))
            }))
        };

        return J(
            ("type", "card"),
            ("height", 128),
            ("padding", 12),
            ("gap", 8),
            ("style", J(("background", "#26808080"), ("border", "@border"), ("stroke", 1), ("radius", 10), ("clip", true))),
            ("children", items));
    }

    async Task UpdateNavBadge(bool live)
    {
        if (!patchNavSupported || navBadgeLive == live) return;
        navBadgeLive = live;
        await Send(J(
            ("type", "ui.patch_nav"),
            ("id", "endpoint"),
            ("ui", live
                ? J(("badge", "LIVE"), ("badgeColor", "@success"))
                : J(("badge", "")))));
    }

    async Task View()
    {
        bool active = engine != null;
        bool waiting = request != null;
        var (aOk, aWarn) = DeviceHealth(a);
        var (bOk, bWarn) = DeviceHealth(b);
        bool valid = aOk && bOk && !string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

        string badgeText = active
            ? (engine!.Received ? T("badge.live") : T("badge.waiting"))
            : waiting ? T("badge.connecting")
            : statusFailed ? T("badge.check")
            : T("badge.idle");
        string badgeColor = active ? "@success" : statusFailed ? "@fail" : "@text.secondary";

        var nodes = new List<object>
        {
            J(("type", "row"), ("gap", 8), ("align", "center"), ("children", new object[]
            {
                J(("type", "text"), ("text", T("title")), ("weight", 1), ("wrap", true), ("style", J(("fontSize", 21), ("fontWeight", 650)))),
                J(("type", "badge"), ("text", badgeText), ("style", J(("color", badgeColor))))
            })),
            EndpointCard("source", T("source"), a, T("role.src"), aWarn),
            J(("type", "row"), ("height", 28), ("gap", 8), ("align", "center"), ("children", new object[]
            {
                J(("type", "text"), ("text", "↓"), ("width", 22), ("style", J(("fontSize", 18), ("color", active ? "@accent" : "@text.secondary")))),
                J(("type", "text"), ("text", T("flow.hint")), ("weight", 1), ("wrap", true), ("style", J(("fontSize", 12), ("color", "@text.secondary")))),
                J(("type", "secondary_button"), ("id", "swap"), ("text", "⇄ " + T("swap")), ("onClick", "swap"),
                    ("width", 100), ("height", 26), ("disabled", a.Length == 0 && b.Length == 0))
            })),
            EndpointCard("destination", T("dest"), b, T("role.dst"), bWarn),
            ControlsCard(),
            J(("type", "accent_button"), ("id", "toggle"), ("text", (active || waiting) ? T("stop") : T("start")),
                ("onClick", "toggle"), ("height", 36), ("disabled", !active && !waiting && (!tapSupported || !valid)))
        };

        string statusLine = FormatStatus();
        if (statusLine.Length > 0)
        {
            nodes.Add(J(("type", "text"), ("text", statusLine), ("wrap", true), ("autoHeight", true),
                ("style", J(("color", statusFailed ? "@fail" : "@text.secondary"), ("fontSize", 12.5)))));
        }

        string telemetry = FormatTelemetry();
        if (active)
        {
            nodes.Add(J(("type", "text"), ("id", "telemetry"), ("$bind", "telemetry"), ("text", telemetry),
                ("tabular-nums", true), ("wrap", true), ("autoHeight", true),
                ("style", J(("color", "@text.secondary"), ("fontSize", 12)))));
        }

        nodes.Add(J(("type", "row"), ("gap", 8), ("wrap", true), ("children", new object[]
        {
            J(("type", "secondary_button"), ("id", "refresh"), ("text", T("refresh")), ("onClick", "refresh"), ("width", 98), ("height", 30)),
            J(("type", "secondary_button"), ("id", "help"), ("text", showHelp ? T("help.hide") : T("help.show")), ("onClick", "help"), ("width", 98), ("height", 30))
        })));

        if (showHelp)
        {
            nodes.Add(J(("type", "text"), ("autoHeight", true), ("text", T("help.body")), ("wrap", true),
                ("style", J(("color", "@text.secondary"), ("fontSize", 12)))));
        }

        string gainText = muted ? T("muted") : $"{gainPercent}%";
        double peak = active ? Math.Round(engine!.Peak, 3) : 0;
        lastPatchedPeak = peak;
        lastPatchedTelemetry = telemetry;

        var state = J(
            ("gain", gainPercent),
            ("gain_label", gainText),
            ("peak", peak),
            ("preset", PresetLabel(preset)),
            ("telemetry", telemetry));

        var ui = J(
            ("slot", "main.sidebar"),
            ("title", T("title")),
            ("titles", J(("zh-CN", "设备跟播"), ("zh-TW", "裝置跟播"), ("en-US", "Endpoint Mirror"))),
            ("nav", J(("icon", "Speaker"))),
            ("state", state),
            ("root", J(("type", "scroll"), ("padding", 16), ("gap", 10), ("children", nodes))));

        await Send(J(("type", "ui.set_view"), ("id", "endpoint"), ("ui", ui)));
        await UpdateNavBadge(active);
    }

    async Task PatchLiveTelemetry()
    {
        if (engine is null || suspended) return;
        double peak = Math.Round(engine.Peak, 3);
        string telemetry = FormatTelemetry();
        if (Math.Abs(peak - lastPatchedPeak) < 0.005 && telemetry == lastPatchedTelemetry) return;
        lastPatchedPeak = peak;
        lastPatchedTelemetry = telemetry;
        await Send(J(
            ("type", "ui.patch_state"),
            ("id", "endpoint"),
            ("ui", J(("peak", peak), ("telemetry", telemetry)))));
    }

    void StopLocal(string key, string detail = "", bool failed = false)
    {
        var e = engine;
        engine = null;
        request = null;
        activeStream = null;
        opened = 0;
        wrongSource = false;
        opening = default;
        e?.Dispose();
        SetStatus(key, detail, failed);
    }

    async Task StopTap(string key, string detail = "", bool failed = false)
    {
        bool subscribed = request != null || activeStream != null;
        StopLocal(key, detail, failed);
        if (subscribed) await Send(J(("type", "audio.tap"), ("id", "stop" + Guid.NewGuid().ToString("N")), ("node", Sink)));
    }

    async Task BeginTap()
    {
        request = "tap" + Guid.NewGuid().ToString("N");
        requestAt = Environment.TickCount64;
        SetStatus("msg.waiting_tap");
        await Send(J(("type", "audio.tap"), ("id", request), ("node", Sink), ("value", "device:" + a), ("ui", J(("background", true)))));
    }

    async Task TapReply(JsonElement j)
    {
        if (request == null || Str(j, "id") != request) return;
        if (Str(j, "type") != "reply" || !j.TryGetProperty("ok", out var ok) || ok.ValueKind != JsonValueKind.True || opened != 1 || wrongSource)
        {
            string key = wrongSource ? "err.wrong_source" : opened > 1 ? "err.multi_stream" : "err.tap_denied";
            await StopTap(key, failed: true);
            await View();
            return;
        }
        try
        {
            if (string.IsNullOrEmpty(opening.Stream) || string.IsNullOrEmpty(opening.Map) || string.IsNullOrEmpty(opening.Signal))
                throw new IOException("Incomplete audio stream metadata");
            var candidate = new Mirror(preset, gainPercent, muted);
            engine = candidate;
            candidate.Start(a, b, opening.Map, opening.Signal);
            activeStream = opening.Stream;
            request = null;
            opening = default;
            opened = 0;
            SetStatus("");
        }
        catch (Exception e)
        {
            await StopTap("msg.start_fail_prefix", Strings.FriendlyError(lang, e), failed: true);
        }
        await View();
    }

    async Task HandleUiEvent(JsonElement j)
    {
        string node = Str(j, "node"), verb = Str(j, "verb");

        if (verb == "change" && (node == "source" || node == "destination"))
        {
            string value = Str(j, "value");
            if (string.IsNullOrWhiteSpace(value)) return;
            bool wasRunning = engine != null || request != null;
            if (wasRunning) await StopTap("msg.changed");
            else SetStatus("");
            if (node == "source") a = value; else b = value;
            if (!Save()) SetStatus("err.save_failed", failed: true);
            else if (string.Equals(a, b, StringComparison.OrdinalIgnoreCase)) SetStatus("err.same", failed: true);
            await View();
            return;
        }

        if (verb == "change" && node == "gain")
        {
            if (double.TryParse(Str(j, "value"), NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed))
            {
                int next = Math.Clamp((int)Math.Round(parsed), 0, 200);
                bool resetVisibilityChanged = (gainPercent == 100) != (next == 100);
                gainPercent = next;
                engine?.SetGain(gainPercent, muted);
                Save();
                if (resetVisibilityChanged)
                {
                    await View();
                }
                else
                {
                    await Send(J(("type", "ui.patch_state"), ("id", "endpoint"),
                        ("ui", J(("gain", gainPercent), ("gain_label", muted ? T("muted") : $"{gainPercent}%")))));
                }
            }
            return;
        }

        if (verb == "change" && node == "preset")
        {
            var next = ParsePresetLabel(Str(j, "value"));
            if (next.Id == preset.Id) return;
            preset = next;
            Save();
            bool wasActive = engine != null || request != null;
            if (wasActive && tapSupported && CoreAudio.IsActive(a) && CoreAudio.IsActive(b) &&
                !string.Equals(a, b, StringComparison.OrdinalIgnoreCase))
            {
                await StopTap("");
                await BeginTap();
            }
            await View();
            return;
        }

        if (verb != "onClick") return;

        if (node == "mute")
        {
            muted = !muted;
            engine?.SetGain(gainPercent, muted);
            Save();
            await View();
            return;
        }

        if (node == "reset_gain")
        {
            gainPercent = 100;
            engine?.SetGain(gainPercent, muted);
            Save();
            await View();
            return;
        }

        if (node == "swap")
        {
            if (a.Length == 0 && b.Length == 0) return;
            bool wasRunning = engine != null || request != null;
            if (wasRunning) await StopTap("msg.changed");
            else SetStatus("");
            (a, b) = (b, a);
            if (!Save()) SetStatus("err.save_failed", failed: true);
            else if (a.Length > 0 && string.Equals(a, b, StringComparison.OrdinalIgnoreCase)) SetStatus("err.same", failed: true);
            await View();
            return;
        }

        if (node == "help")
        {
            showHelp = !showHelp;
            await View();
            return;
        }

        if (node == "refresh")
        {
            if ((engine != null || request != null) && (!CoreAudio.IsActive(a) || !CoreAudio.IsActive(b)))
                await StopTap("err.device_lost", failed: true);
            await View();
            return;
        }

        if (node != "toggle") return;
        if (engine != null || request != null)
        {
            await StopTap("");
            await View();
            return;
        }
        if (a.Length == 0 || b.Length == 0 || string.Equals(a, b, StringComparison.OrdinalIgnoreCase))
        {
            SetStatus("err.same", failed: true);
            await View();
            return;
        }
        if (!tapSupported || !CoreAudio.IsActive(a) || !CoreAudio.IsActive(b))
        {
            SetStatus("err.device_lost", failed: true);
            await View();
            return;
        }
        await BeginTap();
        await View();
    }

    static bool Has(JsonElement j, string array, string value) =>
        j.TryGetProperty(array, out var list) && list.ValueKind == JsonValueKind.Array &&
        list.EnumerateArray().Any(v => v.ValueKind == JsonValueKind.String && v.GetString() == value);

    public async Task Run(string token)
    {
        try
        {
            await Send(J(("type", "hello"), ("api", 1), ("token", token)));
            Task<string?> pending = input.ReadLineAsync();
            long ping = Environment.TickCount64;
            long lastDeviceCheck = Environment.TickCount64;
            bool registered = false;
            bool wasReceived = false;

            for (;;)
            {
                long now = Environment.TickCount64;
                int heartbeatDue = (int)Math.Max(50, 3500 - (now - ping));
                int waitMs = request != null
                    ? Math.Min(heartbeatDue, 250)
                    : engine != null
                        ? Math.Min(heartbeatDue, suspended ? 1500 : 180)
                        : (registered && !tapSupported && statusKey == "err.checking")
                            ? Math.Min(heartbeatDue, 500)
                            : heartbeatDue;

                if (await Task.WhenAny(pending, Task.Delay(waitMs)) == pending)
                {
                    var line = await pending;
                    if (line == null || line.Length > 1_048_576) break;
                    if (line.Length > 0)
                    {
                        using var doc = JsonDocument.Parse(line);
                        var j = doc.RootElement;
                        switch (Str(j, "type"))
                        {
                            case "configure":
                                var nextLang = Strings.Parse(Str(j, "language"));
                                if (!registered)
                                {
                                    lang = nextLang;
                                    dir = Str(j, "data");
                                    Load();
                                    requestAt = Environment.TickCount64;
                                    await Send(J(("type", "register"), ("verb", "host.describe"), ("nodes", new[] { Sink })));
                                    registered = true;
                                    SetStatus("err.checking");
                                    await View();
                                }
                                else if (nextLang != lang)
                                {
                                    lang = nextLang;
                                    await View();
                                }
                                break;
                            case "shutdown":
                                return;
                            case "host.capabilities" when registered:
                                tapSupported = j.TryGetProperty("capabilities", out var caps) &&
                                    Has(caps, "features", "audio.tap") &&
                                    Has(caps, "permissions", "audio.background");
                                patchNavSupported = j.TryGetProperty("capabilities", out var caps2) &&
                                    Has(caps2, "features", "ui.patch_nav");
                                if (engine == null && request == null)
                                {
                                    if (tapSupported) SetStatus("");
                                    else SetStatus("err.unsupported", failed: true);
                                }
                                await View();
                                break;
                            case "ui.suspend" when registered && Str(j, "id") == "endpoint":
                                suspended = true;
                                break;
                            case "ui.resume" when registered && Str(j, "id") == "endpoint":
                                suspended = false;
                                if (engine != null) await PatchLiveTelemetry();
                                break;
                            case "open" when registered && Str(j, "node") == Sink:
                                if (request != null)
                                {
                                    opened++;
                                    if (j.TryGetProperty("payload", out var metadata) && metadata.ValueKind != JsonValueKind.Null)
                                    {
                                        wrongSource |= metadata.ValueKind != JsonValueKind.Object ||
                                            Str(metadata, "kind") != "device" ||
                                            !string.Equals(Str(metadata, "source"), "device:" + a, StringComparison.OrdinalIgnoreCase);
                                    }
                                    opening = (Str(j, "stream"), Str(j, "map"), Str(j, "signal"));
                                }
                                break;
                            case "close" when registered:
                                var closed = Str(j, "stream");
                                if (closed.Length != 0 && (closed == activeStream || request != null && opened != 0 && closed == opening.Stream))
                                {
                                    await StopTap("err.host_closed", failed: true);
                                    await View();
                                }
                                break;
                            case "reply" or "ui.error" when registered:
                                await TapReply(j);
                                break;
                            case "ui.event" when registered && Str(j, "id") == "endpoint":
                                await HandleUiEvent(j);
                                break;
                        }
                    }
                    pending = input.ReadLineAsync();
                }

                now = Environment.TickCount64;
                if (now - ping >= 3500)
                {
                    await Send(J(("type", "heartbeat")));
                    ping = now;
                }
                if (registered && !tapSupported && statusKey == "err.checking" && now - requestAt > 4000)
                {
                    SetStatus("err.unsupported", failed: true);
                    await View();
                }
                if (request != null && now - requestAt > 5000)
                {
                    await StopTap("err.timeout", failed: true);
                    await View();
                }
                if (engine != null)
                {
                    try
                    {
                        if (engine.Fault is { } fault) throw fault;
                        if (now - lastDeviceCheck >= 2000)
                        {
                            engine.CheckDevices();
                            lastDeviceCheck = now;
                        }
                        if (engine.Received && !wasReceived)
                        {
                            wasReceived = true;
                            await View();
                        }
                        else if (!suspended)
                        {
                            await PatchLiveTelemetry();
                        }
                    }
                    catch (Exception e)
                    {
                        wasReceived = false;
                        await StopTap("msg.stop_prefix", Strings.FriendlyError(lang, e), failed: true);
                        await View();
                    }
                }
                else
                {
                    wasReceived = false;
                }
            }
        }
        finally
        {
            StopLocal("");
        }
    }
}

internal static class Program
{
    public static async Task<int> Main()
    {
        var pipe = Environment.GetEnvironmentVariable("SR_PLUGIN_PIPE");
        var token = Environment.GetEnvironmentVariable("SR_PLUGIN_TOKEN");
        if (string.IsNullOrEmpty(pipe) || string.IsNullOrEmpty(token)) return 2;
        try
        {
            using var client = new NamedPipeClientStream(".", pipe, PipeDirection.InOut, PipeOptions.Asynchronous);
            await client.ConnectAsync(3000);
            await new App(client).Run(token);
            return 0;
        }
        catch { return 3; }
    }
}
