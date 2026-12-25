using System.Globalization;
using System.IO.MemoryMappedFiles;
using System.IO.Pipes;
using System.Numerics;
using System.Runtime.InteropServices;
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

        (Lang.ZhCn, "subtitle") => "把一台设备的声音实时同步给另一台耳机或音箱 · 不改系统默认设备",
        (Lang.ZhTw, "subtitle") => "把一台裝置的聲音即時同步給另一台耳機或喇叭 · 不改系統預設裝置",
        (Lang.EnUs, "subtitle") => "Copy playback audio in real time to a second headset or speaker without changing defaults",

        (Lang.ZhCn, "hero.need_dest") => "已选好声音来源，再选一台跟播设备即可同时出声",
        (Lang.ZhTw, "hero.need_dest") => "已選好聲音來源，再選一台跟播裝置即可同時出聲",
        (Lang.EnUs, "hero.need_dest") => "Source ready — pick a target device below to mirror audio",

        (Lang.ZhCn, "hero.ready_fmt") => "准备就绪 · {0} → {1}",
        (Lang.ZhTw, "hero.ready_fmt") => "準備就緒 · {0} → {1}",
        (Lang.EnUs, "hero.ready_fmt") => "Ready · {0} → {1}",

        (Lang.ZhCn, "hero.connecting") => "正在连接原播放设备…",
        (Lang.ZhTw, "hero.connecting") => "正在連線原播放裝置…",
        (Lang.EnUs, "hero.connecting") => "Connecting to source device...",

        (Lang.ZhCn, "hero.live_fmt") => "正在跟播 · {0} → {1}",
        (Lang.ZhTw, "hero.live_fmt") => "正在跟播 · {0} → {1}",
        (Lang.EnUs, "hero.live_fmt") => "Mirroring · {0} → {1}",

        (Lang.ZhCn, "hero.check") => "设备状态需要确认",
        (Lang.ZhTw, "hero.check") => "裝置狀態需要確認",
        (Lang.EnUs, "hero.check") => "Check device selection",

        (Lang.ZhCn, "label.source") => "听哪台",
        (Lang.ZhTw, "label.source") => "聽哪台",
        (Lang.EnUs, "label.source") => "Source",

        (Lang.ZhCn, "label.dest") => "传给谁",
        (Lang.ZhTw, "label.dest") => "傳給誰",
        (Lang.EnUs, "label.dest") => "Mirror to",

        (Lang.ZhCn, "pick.dest") => "请选择要同步出声的耳机或音箱",
        (Lang.ZhTw, "pick.dest") => "請選擇要同步出聲的耳機或喇叭",
        (Lang.EnUs, "pick.dest") => "Select second headset or speaker",

        (Lang.ZhCn, "pick.src") => "请选择原播放设备",
        (Lang.ZhTw, "pick.src") => "請選擇原播放裝置",
        (Lang.EnUs, "pick.src") => "Select source playback device",

        (Lang.ZhCn, "swap") => "对调设备",
        (Lang.ZhTw, "swap") => "對調裝置",
        (Lang.EnUs, "swap") => "Swap",

        (Lang.ZhCn, "start") => "开始跟播",
        (Lang.ZhTw, "start") => "開始跟播",
        (Lang.EnUs, "start") => "Start mirroring",

        (Lang.ZhCn, "stop") => "停止跟播",
        (Lang.ZhTw, "stop") => "停止跟播",
        (Lang.EnUs, "stop") => "Stop mirroring",

        (Lang.ZhCn, "cancel_connect") => "取消连接",
        (Lang.ZhTw, "cancel_connect") => "取消連線",
        (Lang.EnUs, "cancel_connect") => "Cancel",

        (Lang.ZhCn, "hint.ready") => "点上方按钮即可两台设备同时出声，关掉窗口后也会在后台继续跟播",
        (Lang.ZhTw, "hint.ready") => "點上方按鈕即可兩台裝置同時出聲，關掉視窗後也會在背景繼續跟播",
        (Lang.EnUs, "hint.ready") => "Click above so both devices play together — keeps running after closing the window",

        (Lang.ZhCn, "hint.need_dest") => "上面默认跟着系统播放设备走，只需在「传给谁」里选第二台耳机或音箱",
        (Lang.ZhTw, "hint.need_dest") => "上面預設跟著系統播放裝置走，只需在「傳給誰」裡選第二台耳機或喇叭",
        (Lang.EnUs, "hint.need_dest") => "Source follows your system default output — just pick a second device above",

        (Lang.ZhCn, "controls.title") => "跟播音量与同步手感",
        (Lang.ZhTw, "controls.title") => "跟播音量與同步手感",
        (Lang.EnUs, "controls.title") => "Mirror Volume & Sync",

        (Lang.ZhCn, "mute") => "静音",
        (Lang.ZhTw, "mute") => "靜音",
        (Lang.EnUs, "mute") => "Mute",

        (Lang.ZhCn, "unmute") => "恢复",
        (Lang.ZhTw, "unmute") => "恢復",
        (Lang.EnUs, "unmute") => "Unmute",

        (Lang.ZhCn, "muted") => "已静音",
        (Lang.ZhTw, "muted") => "已靜音",
        (Lang.EnUs, "muted") => "Muted",

        (Lang.ZhCn, "reset") => "100%",
        (Lang.ZhTw, "reset") => "100%",
        (Lang.EnUs, "reset") => "100%",

        (Lang.ZhCn, "buffer") => "同步手感",
        (Lang.ZhTw, "buffer") => "同步手感",
        (Lang.EnUs, "buffer") => "Sync feel",

        (Lang.ZhCn, "preset.low") => "低延迟",
        (Lang.ZhTw, "preset.low") => "低延遲",
        (Lang.EnUs, "preset.low") => "Low latency",

        (Lang.ZhCn, "preset.balanced") => "平衡（推荐）",
        (Lang.ZhTw, "preset.balanced") => "平衡（推薦）",
        (Lang.EnUs, "preset.balanced") => "Balanced",

        (Lang.ZhCn, "preset.stable") => "更稳防卡",
        (Lang.ZhTw, "preset.stable") => "更穩防卡",
        (Lang.EnUs, "preset.stable") => "Stable",

        (Lang.ZhCn, "badge.idle") => "未开启",
        (Lang.ZhTw, "badge.idle") => "未開啟",
        (Lang.EnUs, "badge.idle") => "Stopped",

        (Lang.ZhCn, "badge.connecting") => "连接中…",
        (Lang.ZhTw, "badge.connecting") => "連線中…",
        (Lang.EnUs, "badge.connecting") => "Connecting",

        (Lang.ZhCn, "badge.waiting") => "等待声音",
        (Lang.ZhTw, "badge.waiting") => "等待聲音",
        (Lang.EnUs, "badge.waiting") => "Waiting",

        (Lang.ZhCn, "badge.live") => "正在跟播",
        (Lang.ZhTw, "badge.live") => "正在跟播",
        (Lang.EnUs, "badge.live") => "Mirroring",

        (Lang.ZhCn, "badge.check") => "需检查",
        (Lang.ZhTw, "badge.check") => "需檢查",
        (Lang.EnUs, "badge.check") => "Check",

        (Lang.ZhCn, "help.title") => "使用说明与注意事项",
        (Lang.ZhTw, "help.title") => "使用說明與注意事項",
        (Lang.EnUs, "help.title") => "Guide & Notes",

        (Lang.ZhCn, "help.body") => "通过 SonicRoute 宿主端点环回实时取流，以 WASAPI 共享模式同步输出到跟播设备。不修改系统默认设备或应用路由，不录音、不联网；耳机拔插或默认设备切换时会自动感知；请勿把两台设备互相对跟以免产生回声环路。",
        (Lang.ZhTw, "help.body") => "透過 SonicRoute 宿主端點環回即時取流，以 WASAPI 共用模式同步輸出至跟播裝置。不修改系統預設裝置或應用程式路由，不錄音、不聯網；耳機拔插或預設裝置切換時會自動感知；請勿把兩台裝置互相對跟以免產生回聲環路。",
        (Lang.EnUs, "help.body") => "Captures playback via SonicRoute endpoint loopback and outputs in WASAPI shared mode without altering defaults or app routes. Detects hot-plug and default device switches automatically; never mirror two devices back into each other.",

        (Lang.ZhCn, "privacy.note") => "纯本地内存实时转发 · 不录音、不写硬盘、不联网",
        (Lang.ZhTw, "privacy.note") => "純本機記憶體即時轉發 · 不錄音、不寫硬碟、不聯網",
        (Lang.EnUs, "privacy.note") => "Local RAM streaming only · no recording, disk writes, or network",

        (Lang.ZhCn, "refresh") => "重新检测设备",
        (Lang.ZhTw, "refresh") => "重新偵測裝置",
        (Lang.EnUs, "refresh") => "Recheck devices",

        (Lang.ZhCn, "dev.sys_default") => "默认设备",
        (Lang.ZhTw, "dev.sys_default") => "預設裝置",
        (Lang.EnUs, "dev.sys_default") => "Default output",

        (Lang.ZhCn, "dev.disconnected_fmt") => "设备已断开（{0}），重新插上后会自动恢复可选",
        (Lang.ZhTw, "dev.disconnected_fmt") => "裝置已中斷（{0}），重新插上後會自動恢復可選",
        (Lang.EnUs, "dev.disconnected_fmt") => "Device disconnected ({0}); reconnect it to continue",

        (Lang.ZhCn, "dev.no_default") => "当前没有可用的系统默认播放设备",
        (Lang.ZhTw, "dev.no_default") => "目前沒有可用的系統預設播放裝置",
        (Lang.EnUs, "dev.no_default") => "No active system default playback device",

        (Lang.ZhCn, "err.same") => "听哪台和传给谁不能是同一台设备，请换一台",
        (Lang.ZhTw, "err.same") => "聽哪台和傳給誰不能是同一台裝置，請換一台",
        (Lang.EnUs, "err.same") => "Source and target cannot be the same playback device",

        (Lang.ZhCn, "err.default_loop") => "系统默认设备与跟播目标相同，已自动停止避免回声",
        (Lang.ZhTw, "err.default_loop") => "系統預設裝置與跟播目標相同，已自動停止避免回聲",
        (Lang.EnUs, "err.default_loop") => "System default switched onto the target device — stopped to avoid echo",

        (Lang.ZhCn, "err.checking") => "正在连接 SonicRoute…",
        (Lang.ZhTw, "err.checking") => "正在連線 SonicRoute…",
        (Lang.EnUs, "err.checking") => "Connecting to SonicRoute...",

        (Lang.ZhCn, "err.unsupported") => "请升级至 SonicRoute 2.20 或更新版本",
        (Lang.ZhTw, "err.unsupported") => "請升級至 SonicRoute 2.20 或更新版本",
        (Lang.EnUs, "err.unsupported") => "Requires SonicRoute 2.20 or later",

        (Lang.ZhCn, "err.wrong_source") => "启动失败 · 宿主返回的音频流与所选原设备不符",
        (Lang.ZhTw, "err.wrong_source") => "啟動失敗 · 宿主傳回的音訊串流與所選原裝置不符",
        (Lang.EnUs, "err.wrong_source") => "Start failed · Host stream does not match selected source device",

        (Lang.ZhCn, "err.multi_stream") => "启动失败 · 收到多个音频流，请移除手动路由后重试",
        (Lang.ZhTw, "err.multi_stream") => "啟動失敗 · 收到多個音訊串流，請移除手動路由後重試",
        (Lang.EnUs, "err.multi_stream") => "Start failed · Multiple audio streams received; remove manual routes",

        (Lang.ZhCn, "err.tap_denied") => "启动失败 · 宿主未授予后台采集或未打开音频流",
        (Lang.ZhTw, "err.tap_denied") => "啟動失敗 · 宿主未授予背景擷取或未開啟音訊串流",
        (Lang.EnUs, "err.tap_denied") => "Start failed · Background capture not granted or stream failed",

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

        (Lang.ZhCn, "msg.changed") => "已更换设备，点上方「开始跟播」即可继续",
        (Lang.ZhTw, "msg.changed") => "已更換裝置，點上方「開始跟播」即可繼續",
        (Lang.EnUs, "msg.changed") => "Device changed — click Start mirroring to continue",

        (Lang.ZhCn, "msg.start_fail_prefix") => "启动失败 · ",
        (Lang.ZhTw, "msg.start_fail_prefix") => "啟動失敗 · ",
        (Lang.EnUs, "msg.start_fail_prefix") => "Start failed · ",

        (Lang.ZhCn, "msg.stop_prefix") => "已停止 · ",
        (Lang.ZhTw, "msg.stop_prefix") => "已停止 · ",
        (Lang.EnUs, "msg.stop_prefix") => "Stopped · ",

        (Lang.ZhCn, "telemetry.fmt") => "✓ 实时同步中 · 缓冲 {0:F0} ms · 宿主丢帧 {1} · 重置 {2}",
        (Lang.ZhTw, "telemetry.fmt") => "✓ 即時同步中 · 緩衝 {0:F0} ms · 宿主掉幀 {1} · 重置 {2}",
        (Lang.EnUs, "telemetry.fmt") => "✓ Syncing · Buffer {0:F0} ms · Host drops {1} · Resets {2}",

        (Lang.ZhCn, "telemetry.wait") => "已连接 · 原设备播放声音后会自动同步出声",
        (Lang.ZhTw, "telemetry.wait") => "已連線 · 原裝置播放聲音後會自動同步出聲",
        (Lang.EnUs, "telemetry.wait") => "Connected · Starts playing automatically once the source emits sound",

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
    readonly Action onWake;
    string? source, target;
    NativeOutput? render;
    Exception? fault;
    int received;
    int gainPercent;
    int muted;
    long hostDrops;
    Task? consumer;

    internal Mirror(BufferProfile profile, int initialGainPercent, bool initialMuted, Action onWake)
    {
        this.profile = profile;
        this.onWake = onWake;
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
        if (!cancel.IsCancellationRequested && Interlocked.CompareExchange(ref fault, e, null) == null)
            onWake();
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
                        if (Interlocked.Exchange(ref received, 1) == 0) onWake();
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
    const string ViewId = "endpoint";
    const string Sink = "tap";
    const int AnimationGuardMs = 240;

    readonly StreamReader input = new(pipe, new UTF8Encoding(false), false, 4096, true);
    readonly StreamWriter output = new(pipe, new UTF8Encoding(false), 4096, true) { AutoFlush = true, NewLine = "\n" };
    readonly AsyncSignal wake = new();

    // Out-of-the-box default: Source follows system default playback device so users only pick one target device!
    string a = CoreAudio.SystemDefaultRenderId;
    string b = "";
    string dir = "";
    int gainPercent = 100;
    bool muted;
    BufferProfile preset = BufferProfile.Balanced;
    Strings.Lang lang = Strings.Lang.ZhCn;
    bool registered;
    bool helpExpanded;
    bool suspended = true;
    bool tapSupported;
    bool patchNavSupported;
    bool navBadgeLive;

    string statusKey = "";
    string statusDetail = "";
    bool statusFailed;

    Mirror? engine;
    string? request, activeStream;
    string activeTapSourceId = "";
    string pendingTapSourceId = "";
    long requestAt;
    int opened;
    bool wrongSource;
    (string Stream, string Map, string Signal) opening;

    DeviceWatcher? deviceWatcher;
    long deviceChangeDueAt;

    // Animation-preserving diff state (zero unnecessary ui.set_view rebuilds!)
    long lastInteractiveAnimAt;
    long meterSyncDueAt;
    long presetReconnectDueAt;
    string lastSentMeterSrc = "";
    double lastPatchedPeak = -1;
    string lastPatchedStatusLine = "";
    string lastPatchedBadge = "";
    bool lastPatchedBadgeIdle = true;
    string lastPatchedHero = "";

    string T(string key) => Strings.T(lang, key);
    string F(string key, params object[] args) => string.Format(CultureInfo.InvariantCulture, T(key), args);
    static string Str(JsonElement j, string name) => j.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
    static int IntVal(JsonElement j, string name, int fallback) => j.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out int n) ? n : fallback;
    static bool BoolVal(JsonElement j, string name, bool fallback) => j.TryGetProperty(name, out var v) && v.ValueKind is JsonValueKind.True or JsonValueKind.False ? v.GetBoolean() : fallback;
    static Dictionary<string, object?> J(params (string Key, object? Value)[] fields) => Wire.Object(fields);

    async Task Send(object v) => await output.WriteLineAsync(Wire.Encode(v)).WaitAsync(TimeSpan.FromSeconds(5));

    bool IsSourceDefault() =>
        string.IsNullOrWhiteSpace(a) ||
        string.Equals(a, CoreAudio.SystemDefaultRenderId, StringComparison.OrdinalIgnoreCase);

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
            string savedA = Str(root, "a");
            a = string.IsNullOrWhiteSpace(savedA) ? CoreAudio.SystemDefaultRenderId : savedA;
            b = Str(root, "b");
            gainPercent = Math.Clamp(IntVal(root, "gain", 100), 0, 200);
            muted = BoolVal(root, "muted", false);
            preset = BufferProfile.Parse(Str(root, "preset"));
        }
        catch { a = CoreAudio.SystemDefaultRenderId; b = ""; gainPercent = 100; muted = false; preset = BufferProfile.Balanced; }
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

    (bool Active, string ConcreteId, string Name, string Warning) ResolveSource()
    {
        if (IsSourceDefault())
        {
            var def = CoreAudio.GetDefaultRender();
            if (def is null) return (false, "", T("dev.sys_default"), T("dev.no_default"));
            return (true, def.Value.Id, def.Value.Name, "");
        }
        var (ok, name) = CoreAudio.Describe(a);
        string disp = name.Length > 0 ? name : a;
        return ok ? (true, a, disp, "") : (false, a, disp, F("dev.disconnected_fmt", disp));
    }

    (bool Active, string Name, string Warning) ResolveDest()
    {
        if (string.IsNullOrWhiteSpace(b)) return (false, "", "");
        var (ok, name) = CoreAudio.Describe(b);
        string disp = name.Length > 0 ? name : b;
        return ok ? (true, disp, "") : (false, disp, F("dev.disconnected_fmt", disp));
    }

    static string ShortName(string name)
    {
        if (name.Length <= 20) return name;
        return name[..19] + "…";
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

    string ComputeMeterSource()
    {
        if (engine != null && activeTapSourceId.Length > 0 && !activeTapSourceId.Any(char.IsControl))
            return "device:" + activeTapSourceId;
        return "";
    }

    string FormatLiveStatusLine()
    {
        if (engine == null) return "";
        if (!engine.Received) return T("telemetry.wait");
        return string.Format(CultureInfo.InvariantCulture, T("telemetry.fmt"),
            engine.BufferedMs, engine.HostDrops, engine.Overflows);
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

    Dictionary<string, object?> BuildStateMap(bool includeMeter)
    {
        bool active = engine != null;
        bool waiting = request != null;
        var src = ResolveSource();
        var dst = ResolveDest();
        bool sameDevice = src.ConcreteId.Length > 0 && b.Length > 0 &&
                          string.Equals(src.ConcreteId, b, StringComparison.OrdinalIgnoreCase);
        bool valid = src.Active && dst.Active && !sameDevice;

        string badgeText = active
            ? (engine!.Received ? T("badge.live") : T("badge.waiting"))
            : waiting ? T("badge.connecting")
            : (statusFailed || sameDevice || src.Warning.Length > 0 || dst.Warning.Length > 0) ? T("badge.check")
            : T("badge.idle");
        bool badgeIdle = !active;

        string heroTitle = active
            ? F("hero.live_fmt", ShortName(src.Name), ShortName(dst.Name))
            : waiting ? T("hero.connecting")
            : b.Length == 0 ? T("hero.need_dest")
            : valid ? F("hero.ready_fmt", ShortName(src.Name), ShortName(dst.Name))
            : T("hero.check");

        string statusLine;
        bool statusIsErr;
        if (active)
        {
            statusLine = FormatLiveStatusLine();
            statusIsErr = false;
        }
        else if (FormatStatus() is { Length: > 0 } explicitStatus)
        {
            statusLine = explicitStatus;
            statusIsErr = statusFailed;
        }
        else if (sameDevice)
        {
            statusLine = T("err.same");
            statusIsErr = true;
        }
        else if (src.Warning.Length > 0)
        {
            statusLine = src.Warning;
            statusIsErr = true;
        }
        else if (dst.Warning.Length > 0)
        {
            statusLine = dst.Warning;
            statusIsErr = true;
        }
        else if (b.Length == 0)
        {
            statusLine = T("hint.need_dest");
            statusIsErr = false;
        }
        else
        {
            statusLine = T("hint.ready");
            statusIsErr = false;
        }

        string toggleBtn = active ? T("stop") : waiting ? T("cancel_connect") : T("start");
        bool toggleDisabled = !active && !waiting && (!tapSupported || !valid);
        bool swapDisabled = b.Length == 0 || !src.Active;
        string gainLabel = muted ? T("muted") : $"{gainPercent}%";
        double peak = active && !muted ? Math.Round(engine!.Peak, 3) : 0;

        lastPatchedPeak = peak;
        lastPatchedStatusLine = statusLine;
        lastPatchedBadge = badgeText;
        lastPatchedBadgeIdle = badgeIdle;
        lastPatchedHero = heroTitle;

        var map = J(
            ("status_badge", badgeText),
            ("badge_idle", badgeIdle),
            ("hero_title", heroTitle),
            ("source_id", a.Length > 0 ? a : T("pick.src")),
            ("dest_id", b.Length > 0 ? b : T("pick.dest")),
            ("swap_disabled", swapDisabled),
            ("toggle_btn", toggleBtn),
            ("toggle_disabled", toggleDisabled),
            ("status_line", statusLine),
            ("status_is_err", statusIsErr),
            ("gain", gainPercent),
            ("gain_label", gainLabel),
            ("gain_is_100", gainPercent == 100),
            ("is_muted", muted),
            ("mute_btn", muted ? T("unmute") : T("mute")),
            ("peak", peak),
            ("preset", PresetLabel(preset)),
            ("help_open", helpExpanded));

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
            J(("type", "badge"), ("id", "status_badge"), ("$bind", "status_badge"), ("selected", "badge_idle"),
                ("width", 90), ("height", 24),
                ("style", J(
                    ("fontSize", 11),
                    ("radius", 12),
                    ("color", "@accent"),
                    ("background", "@nav.selected"),
                    ("selected", J(("background", "@surface.alt"))),
                    ("transition", 180))))
        }));

    object MainCard()
    {
        var rows = new List<(object, int)>
        {
            // 1. SonicRoute native section_header + Swap button
            (J(("type", "row"), ("height", 26), ("gap", 10), ("align", "center"), ("children", new object[]
            {
                J(("type", "section_header"), ("id", "hero_header"), ("icon", "Speaker"), ("$bind", "hero_title"),
                    ("weight", 1), ("height", 26)),
                J(("type", "secondary_button"), ("id", "swap"), ("icon", "Switch"), ("text", T("swap")),
                    ("disabled", "swap_disabled"), ("onClick", "swap"),
                    ("width", 102), ("height", 26), ("style", J(("fontSize", 12), ("radius", 6))))
            })), 26),

            // 2. Source device row (default = System Default Playback Device via includeDefault:true!)
            (J(("type", "row"), ("height", 34), ("gap", 8), ("align", "center"), ("children", new object[]
            {
                J(("type", "icon"), ("icon", "Speaker"), ("width", 16), ("height", 16),
                    ("style", J(("color", "@accent")))),
                J(("type", "text"), ("text", T("label.source")), ("width", 58), ("height", 34),
                    ("style", J(("fontSize", 12.5), ("color", "@text.secondary")))),
                J(("type", "device_picker"), ("id", "source"), ("flow", "render"), ("includeDefault", true),
                    ("weight", 1), ("height", 32), ("$bind", "source_id"), ("onChange", "source"))
            })), 34),

            // 3. Target device row
            (J(("type", "row"), ("height", 34), ("gap", 8), ("align", "center"), ("children", new object[]
            {
                J(("type", "icon"), ("icon", "Headphones"), ("width", 16), ("height", 16),
                    ("style", J(("color", "@accent")))),
                J(("type", "text"), ("text", T("label.dest")), ("width", 58), ("height", 34),
                    ("style", J(("fontSize", 12.5), ("color", "@text.secondary")))),
                J(("type", "device_picker"), ("id", "destination"), ("flow", "render"),
                    ("weight", 1), ("height", 32), ("$bind", "dest_id"), ("onChange", "destination"))
            })), 34),

            // 4. Live 60-144 FPS 32-band spectrum strip (reuses audio.tap stream while running; 0% CPU when idle/hidden)
            (J(("type", "column"), ("height", 48), ("padding", 8),
                ("style", J(("background", "@surface.alt"), ("border", "@border"), ("stroke", 1), ("radius", 8))),
                ("children", new object[]
                {
                    J(("type", "spectrum"), ("id", "live_spectrum"), ("source", "$meter_src"),
                        ("bands", 32), ("scale", "log"), ("height", 32),
                        ("style", J(("accent", "@accent"))))
                })), 48),

            // 5. Primary Start/Stop Mirroring button
            (J(("type", "accent_button"), ("id", "toggle"), ("icon", "Play"),
                ("$bind", "toggle_btn"), ("disabled", "toggle_disabled"), ("onClick", "toggle"),
                ("height", 40), ("style", J(("fontSize", 13.5), ("radius", 8)))), 40),

            // 6. Calm 1-line live telemetry / error hint (in-place patch_state, zero layout jump!)
            (J(("type", "text"), ("id", "status_line"), ("$bind", "status_line"), ("selected", "status_is_err"),
                ("height", 18), ("tabular-nums", true),
                ("style", J(
                    ("fontSize", 12),
                    ("color", "@text.secondary"),
                    ("selected", J(("color", "@fail"))),
                    ("transition", 180)))), 18)
        };

        return NativeCard(rows);
    }

    object ControlsCard()
    {
        string[] presetLabels = [T("preset.low"), T("preset.balanced"), T("preset.stable")];
        var tabsStyle = J(("transition", 180), ("fontSize", 12));

        var rows = new List<(object, int)>
        {
            // 1. Section header + live gain readout + Mute + always-present 100% reset button (never cancels slider drag!)
            (J(("type", "row"), ("height", 28), ("gap", 8), ("align", "center"), ("children", new object[]
            {
                J(("type", "section_header"), ("icon", "Headphones"), ("text", T("controls.title")),
                    ("weight", 1), ("height", 28)),
                J(("type", "text"), ("id", "gain_label"), ("$bind", "gain_label"), ("selected", "is_muted"),
                    ("width", 58), ("height", 28), ("align", "right"), ("tabular-nums", true),
                    ("style", J(
                        ("fontSize", 13),
                        ("fontWeight", 600),
                        ("color", "@text.primary"),
                        ("selected", J(("color", "@fail"))),
                        ("transition", 150)))),
                J(("type", "secondary_button"), ("id", "mute"), ("$bind", "mute_btn"), ("selected", "is_muted"),
                    ("onClick", "mute"), ("width", 74), ("height", 28), ("style", J(("fontSize", 12), ("radius", 6)))),
                J(("type", "secondary_button"), ("id", "reset_gain"), ("text", T("reset")),
                    ("disabled", "gain_is_100"), ("onClick", "reset_gain"),
                    ("width", 56), ("height", 28), ("style", J(("fontSize", 12), ("radius", 6))))
            })), 28),

            // 2. Native SonicRoute volume slider with smooth live peak glow
            (J(("type", "volume_slider"), ("id", "gain"), ("min", 0), ("max", 200), ("step", 1),
                ("$bind", "gain"), ("peak", "peak"), ("height", 30), ("onChange", "gain"),
                ("style", J(("transition", 100)))), 30),

            (J(("type", "divider"), ("height", 1)), 1),

            // 3. Buffer preset tabs — native UiSegmentedSwitch with 180ms sliding pill animation!
            (J(("type", "row"), ("height", 30), ("gap", 10), ("align", "center"), ("children", new object[]
            {
                J(("type", "text"), ("text", T("buffer")), ("width", 66), ("height", 30),
                    ("style", J(("fontSize", 12.5), ("color", "@text.secondary")))),
                J(("type", "tabs"), ("id", "preset"), ("weight", 1), ("height", 30),
                    ("$bind", "preset"), ("options", presetLabels), ("onChange", "preset"), ("style", tabsStyle))
            })), 30)
        };

        return NativeCard(rows);
    }

    object GuidePanel() =>
        J(
            ("type", "collapsible"),
            ("id", "help_panel"),
            ("title", T("help.title")),
            ("icon", "Info"),
            ("headerHeight", 38),
            ("padding", 14),
            ("gap", 8),
            ("$bind", "help_open"),
            ("onChange", "help_open"),
            ("children", new object[]
            {
                J(("type", "text"), ("autoHeight", true), ("text", T("help.body")), ("wrap", true),
                    ("style", J(("fontSize", 12), ("color", "@text.secondary")))),
                J(("type", "divider"), ("height", 1)),
                J(("type", "row"), ("height", 28), ("gap", 8), ("align", "center"), ("children", new object[]
                {
                    J(("type", "text"), ("text", T("privacy.note")), ("weight", 1), ("height", 28),
                        ("style", J(("fontSize", 11.5), ("color", "@text.secondary")))),
                    J(("type", "secondary_button"), ("id", "refresh"), ("icon", "Refresh"), ("text", T("refresh")),
                        ("onClick", "refresh"), ("width", 116), ("height", 26), ("style", J(("fontSize", 12), ("radius", 6))))
                }))
            }));

    async Task UpdateNavBadge(bool live)
    {
        if (!patchNavSupported || navBadgeLive == live) return;
        navBadgeLive = live;
        await Send(J(
            ("type", "ui.patch_nav"),
            ("id", ViewId),
            ("ui", live
                ? J(("badge", "LIVE"), ("badgeColor", "@success"))
                : J(("badge", "")))));
    }

    // Full structural mount: ONLY called on initial configure or language change!
    async Task View()
    {
        meterSyncDueAt = 0;
        var state = BuildStateMap(includeMeter: true);
        var nodes = new List<object>
        {
            PageHeader(),
            MainCard(),
            ControlsCard(),
            GuidePanel()
        };

        var ui = J(
            ("slot", "main.sidebar"),
            ("title", T("title")),
            ("titles", J(("zh-CN", "设备跟播"), ("zh-TW", "裝置跟播"), ("en-US", "Endpoint Mirror"))),
            ("nav", J(("icon", "Speaker"))),
            ("state", state),
            ("root", J(("type", "scroll"), ("padding", 18), ("gap", 12), ("children", nodes))));

        await Send(J(("type", "ui.set_view"), ("id", ViewId), ("ui", ui)));
        await UpdateNavBadge(engine != null);
    }

    // Animation-preserving in-place state patch: keeps all UiElements, PluginMotion transitions, and scroll intact!
    async Task PatchStateAsync(bool syncMeter = false)
    {
        if (!registered) return;
        string desiredMeter = ComputeMeterSource();
        bool meterChanged = desiredMeter != lastSentMeterSrc;
        bool allowMeterNow = syncMeter && meterChanged &&
                             Environment.TickCount64 - lastInteractiveAnimAt >= AnimationGuardMs;
        if (meterChanged && !allowMeterNow)
            meterSyncDueAt = Math.Max(meterSyncDueAt, lastInteractiveAnimAt + AnimationGuardMs);
        else if (!meterChanged)
            meterSyncDueAt = 0;

        var patch = BuildStateMap(includeMeter: allowMeterNow);
        await Send(J(("type", "ui.patch_state"), ("id", ViewId), ("ui", patch)));
        await UpdateNavBadge(engine != null);
    }

    async Task PatchLiveTelemetry()
    {
        if (engine is null || suspended) return;
        double peak = muted ? 0 : Math.Round(engine.Peak, 3);
        string statusLine = FormatLiveStatusLine();
        string badgeText = engine.Received ? T("badge.live") : T("badge.waiting");
        if (Math.Abs(peak - lastPatchedPeak) < 0.005 &&
            statusLine == lastPatchedStatusLine &&
            badgeText == lastPatchedBadge)
        {
            return;
        }
        lastPatchedPeak = peak;
        lastPatchedStatusLine = statusLine;
        lastPatchedBadge = badgeText;
        lastPatchedBadgeIdle = false;
        await Send(J(
            ("type", "ui.patch_state"),
            ("id", ViewId),
            ("ui", J(
                ("peak", peak),
                ("status_line", statusLine),
                ("status_is_err", false),
                ("status_badge", badgeText),
                ("badge_idle", false)))));
    }

    void StopLocal(string key, string detail = "", bool failed = false)
    {
        var e = engine;
        engine = null;
        request = null;
        activeStream = null;
        activeTapSourceId = "";
        pendingTapSourceId = "";
        opened = 0;
        wrongSource = false;
        opening = default;
        presetReconnectDueAt = 0;
        e?.Dispose();
        SetStatus(key, detail, failed);
    }

    async Task StopTap(string key, string detail = "", bool failed = false)
    {
        bool subscribed = request != null || activeStream != null;
        StopLocal(key, detail, failed);
        if (subscribed) await Send(J(("type", "audio.tap"), ("id", "stop" + Guid.NewGuid().ToString("N")), ("node", Sink)));
    }

    async Task BeginTap(string concreteSourceId)
    {
        request = "tap" + Guid.NewGuid().ToString("N");
        pendingTapSourceId = concreteSourceId;
        requestAt = Environment.TickCount64;
        opened = 0;
        wrongSource = false;
        opening = default;
        SetStatus("msg.waiting_tap");
        await Send(J(("type", "audio.tap"), ("id", request), ("node", Sink),
            ("value", "device:" + concreteSourceId), ("ui", J(("background", true)))));
    }

    async Task TapReply(JsonElement j)
    {
        if (request == null || Str(j, "id") != request) return;
        if (Str(j, "type") != "reply" || !j.TryGetProperty("ok", out var ok) || ok.ValueKind != JsonValueKind.True || opened != 1 || wrongSource)
        {
            string key = wrongSource ? "err.wrong_source" : opened > 1 ? "err.multi_stream" : "err.tap_denied";
            await StopTap(key, failed: true);
            await PatchStateAsync(syncMeter: true);
            return;
        }
        try
        {
            if (string.IsNullOrEmpty(opening.Stream) || string.IsNullOrEmpty(opening.Map) || string.IsNullOrEmpty(opening.Signal))
                throw new IOException("Incomplete audio stream metadata");
            var candidate = new Mirror(preset, gainPercent, muted, () => wake.Set());
            engine = candidate;
            candidate.Start(pendingTapSourceId, b, opening.Map, opening.Signal);
            activeStream = opening.Stream;
            activeTapSourceId = pendingTapSourceId;
            request = null;
            pendingTapSourceId = "";
            opening = default;
            opened = 0;
            SetStatus("");
        }
        catch (Exception e)
        {
            await StopTap("msg.start_fail_prefix", Strings.FriendlyError(lang, e), failed: true);
        }
        await PatchStateAsync(syncMeter: true);
    }

    async Task HandleDeviceChangeAsync()
    {
        if (!registered) return;
        if (engine != null || request != null)
        {
            var src = ResolveSource();
            var dst = ResolveDest();
            if (!src.Active || !dst.Active)
            {
                await StopTap("err.device_lost", failed: true);
                await PatchStateAsync(syncMeter: true);
                return;
            }
            if (string.Equals(src.ConcreteId, b, StringComparison.OrdinalIgnoreCase))
            {
                await StopTap("err.default_loop", failed: true);
                await PatchStateAsync(syncMeter: true);
                return;
            }
            // If following System Default and default switched to a different active device, seamlessly hand off!
            string currentSrc = engine != null ? activeTapSourceId : pendingTapSourceId;
            if (IsSourceDefault() && !string.Equals(src.ConcreteId, currentSrc, StringComparison.OrdinalIgnoreCase))
            {
                await StopTap("");
                await BeginTap(src.ConcreteId);
                await PatchStateAsync(syncMeter: true);
                return;
            }
        }
        await PatchStateAsync();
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
            await PatchStateAsync(syncMeter: true);
            return;
        }

        if (verb == "change" && node == "gain")
        {
            if (double.TryParse(Str(j, "value"), NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed))
            {
                int next = Math.Clamp((int)Math.Round(parsed), 0, 200);
                if (next == gainPercent) return;
                gainPercent = next;
                engine?.SetGain(gainPercent, muted);
                Save();
                await Send(J(("type", "ui.patch_state"), ("id", ViewId),
                    ("ui", J(
                        ("gain", gainPercent),
                        ("gain_label", muted ? T("muted") : $"{gainPercent}%"),
                        ("gain_is_100", gainPercent == 100)))));
            }
            return;
        }

        if (verb == "change" && node == "preset")
        {
            lastInteractiveAnimAt = Environment.TickCount64;
            var next = ParsePresetLabel(Str(j, "value"));
            if (next.Id == preset.Id) return;
            preset = next;
            Save();
            bool wasActive = engine != null || request != null;
            if (wasActive)
                presetReconnectDueAt = Environment.TickCount64 + AnimationGuardMs;
            await PatchStateAsync(syncMeter: false);
            return;
        }

        if (verb == "change" && (node == "help_open" || node == "@collapse"))
        {
            helpExpanded = Str(j, "value") is "true" or "True" or "1";
            return;
        }

        if (verb != "onClick") return;

        if (node == "mute")
        {
            lastInteractiveAnimAt = Environment.TickCount64;
            muted = !muted;
            engine?.SetGain(gainPercent, muted);
            Save();
            await PatchStateAsync(syncMeter: false);
            return;
        }

        if (node == "reset_gain")
        {
            lastInteractiveAnimAt = Environment.TickCount64;
            if (gainPercent == 100) return;
            gainPercent = 100;
            engine?.SetGain(gainPercent, muted);
            Save();
            await PatchStateAsync(syncMeter: false);
            return;
        }

        if (node == "swap")
        {
            var src = ResolveSource();
            if (b.Length == 0 || !src.Active) return;
            bool wasRunning = engine != null || request != null;
            if (wasRunning) await StopTap("msg.changed");
            else SetStatus("");
            string nextB = src.ConcreteId;
            a = b;
            b = nextB;
            if (!Save()) SetStatus("err.save_failed", failed: true);
            await PatchStateAsync(syncMeter: true);
            return;
        }

        if (node == "refresh")
        {
            await HandleDeviceChangeAsync();
            return;
        }

        if (node != "toggle") return;
        lastInteractiveAnimAt = Environment.TickCount64;
        if (engine != null || request != null)
        {
            await StopTap("");
            await PatchStateAsync(syncMeter: false);
            return;
        }
        var curSrc = ResolveSource();
        var curDst = ResolveDest();
        if (!curSrc.Active || !curDst.Active)
        {
            SetStatus("err.device_lost", failed: true);
            await PatchStateAsync();
            return;
        }
        if (string.Equals(curSrc.ConcreteId, b, StringComparison.OrdinalIgnoreCase))
        {
            SetStatus("err.same", failed: true);
            await PatchStateAsync();
            return;
        }
        if (!tapSupported)
        {
            SetStatus("err.unsupported", failed: true);
            await PatchStateAsync();
            return;
        }
        await BeginTap(curSrc.ConcreteId);
        await PatchStateAsync(syncMeter: false);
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
                    if (line == null || line.Length > 1_048_576) break;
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
            long ping = Environment.TickCount64;
            long capsCheckAt = 0;

            deviceWatcher = new DeviceWatcher(() =>
            {
                Interlocked.Exchange(ref deviceChangeDueAt, Environment.TickCount64 + 180);
                wake.Set();
            });

            for (;;)
            {
                long now = Environment.TickCount64;
                int heartbeatDue = (int)Math.Max(50, 3500 - (now - ping));
                int waitMs = heartbeatDue;

                long devDue = Interlocked.Read(ref deviceChangeDueAt);
                if (devDue > 0) waitMs = Math.Min(waitMs, (int)Math.Max(10, devDue - now));
                if (request != null) waitMs = Math.Min(waitMs, 250);
                if (meterSyncDueAt > 0) waitMs = Math.Min(waitMs, (int)Math.Max(20, meterSyncDueAt - now));
                if (presetReconnectDueAt > 0) waitMs = Math.Min(waitMs, (int)Math.Max(20, presetReconnectDueAt - now));
                if (engine != null && !suspended) waitMs = Math.Min(waitMs, 180);

                wake.Reset();
                var completed = await Task.WhenAny(pendingRead, wake.WaitTask, Task.Delay(waitMs));
                if (completed == pendingRead)
                {
                    if (!await pendingRead) break;
                    while (incoming.Reader.TryRead(out string? line))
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
                                    capsCheckAt = Environment.TickCount64;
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
                                await PatchStateAsync();
                                break;

                            case "ui.suspend" when registered && Str(j, "id") == ViewId:
                                suspended = true;
                                break;

                            case "ui.resume" when registered && Str(j, "id") == ViewId:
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
                                            !string.Equals(Str(metadata, "source"), "device:" + pendingTapSourceId, StringComparison.OrdinalIgnoreCase);
                                    }
                                    opening = (Str(j, "stream"), Str(j, "map"), Str(j, "signal"));
                                }
                                break;

                            case "close" when registered:
                                var closed = Str(j, "stream");
                                if (closed.Length != 0 && (closed == activeStream || request != null && opened != 0 && closed == opening.Stream))
                                {
                                    await StopTap("err.host_closed", failed: true);
                                    await PatchStateAsync(syncMeter: true);
                                }
                                break;

                            case "reply" or "ui.error" when registered:
                                await TapReply(j);
                                break;

                            case "ui.event" when registered && Str(j, "id") == ViewId:
                                await HandleUiEvent(j);
                                break;
                        }
                    }
                    pendingRead = incoming.Reader.WaitToReadAsync().AsTask();
                }

                now = Environment.TickCount64;
                if (now - ping >= 3500)
                {
                    await Send(J(("type", "heartbeat")));
                    ping = now;
                }
                if (registered && !tapSupported && capsCheckAt > 0 && now - capsCheckAt > 4000)
                {
                    capsCheckAt = 0;
                    SetStatus("err.unsupported", failed: true);
                    await PatchStateAsync();
                }
                if (request != null && now - requestAt > 5000)
                {
                    await StopTap("err.timeout", failed: true);
                    await PatchStateAsync(syncMeter: true);
                }

                long dueDev = Interlocked.Read(ref deviceChangeDueAt);
                if (dueDev > 0 && now >= dueDev)
                {
                    Interlocked.Exchange(ref deviceChangeDueAt, 0);
                    await HandleDeviceChangeAsync();
                }

                if (presetReconnectDueAt > 0 && now >= presetReconnectDueAt)
                {
                    presetReconnectDueAt = 0;
                    if (engine != null || request != null)
                    {
                        var curSrc = ResolveSource();
                        var curDst = ResolveDest();
                        if (tapSupported && curSrc.Active && curDst.Active &&
                            !string.Equals(curSrc.ConcreteId, b, StringComparison.OrdinalIgnoreCase))
                        {
                            await StopTap("");
                            await BeginTap(curSrc.ConcreteId);
                            await PatchStateAsync(syncMeter: true);
                        }
                    }
                }

                if (meterSyncDueAt > 0 && now >= meterSyncDueAt)
                {
                    meterSyncDueAt = 0;
                    await PatchStateAsync(syncMeter: true);
                }

                if (engine != null)
                {
                    if (engine.Fault is { } fault)
                    {
                        await StopTap("msg.stop_prefix", Strings.FriendlyError(lang, fault), failed: true);
                        await PatchStateAsync(syncMeter: true);
                    }
                    else if (!suspended)
                    {
                        await PatchLiveTelemetry();
                    }
                }
            }
        }
        finally
        {
            pipeStop.Cancel();
            deviceWatcher?.Dispose();
            StopLocal("");
            try { await readerTask.WaitAsync(TimeSpan.FromMilliseconds(150)); } catch { }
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
            // Keep COM MTA initialized for the entire process lifetime so CoreAudio IMMNotificationClient stays valid.
            using var mta = new CoreAudio.Apartment();
            using var client = new NamedPipeClientStream(".", pipe, PipeDirection.InOut, PipeOptions.Asynchronous);
            await client.ConnectAsync(3000);
            await new App(client).Run(token);
            return 0;
        }
        catch { return 3; }
    }
}
