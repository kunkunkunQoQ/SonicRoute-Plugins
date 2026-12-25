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

        (Lang.ZhCn, "subtitle") => "把一台设备的声音实时同步给一台或多台耳机/音箱 · 不改系统默认设备",
        (Lang.ZhTw, "subtitle") => "把一台裝置的聲音即時同步給一台或多台耳機/喇叭 · 不改系統預設裝置",
        (Lang.EnUs, "subtitle") => "Mirror playback audio to one or more headsets/speakers at once without changing defaults",

        (Lang.ZhCn, "hero.need_dest") => "先在下方选好要同步出声的设备，即可开始跟播",
        (Lang.ZhTw, "hero.need_dest") => "先在下方選好要同步出聲的裝置，即可開始跟播",
        (Lang.EnUs, "hero.need_dest") => "Pick one or more target devices below to start mirroring",

        (Lang.ZhCn, "hero.ready_one") => "准备就绪 · {0} → {1}",
        (Lang.ZhTw, "hero.ready_one") => "準備就緒 · {0} → {1}",
        (Lang.EnUs, "hero.ready_one") => "Ready · {0} → {1}",

        (Lang.ZhCn, "hero.ready_many") => "准备就绪 · {0} → {1} 台设备同时出声",
        (Lang.ZhTw, "hero.ready_many") => "準備就緒 · {0} → {1} 台裝置同時出聲",
        (Lang.EnUs, "hero.ready_many") => "Ready · {0} → {1} devices simultaneously",

        (Lang.ZhCn, "hero.connecting") => "正在连接原播放设备…",
        (Lang.ZhTw, "hero.connecting") => "正在連線原播放裝置…",
        (Lang.EnUs, "hero.connecting") => "Connecting to source device...",

        (Lang.ZhCn, "hero.live_one") => "正在跟播 · {0} → {1}",
        (Lang.ZhTw, "hero.live_one") => "正在跟播 · {0} → {1}",
        (Lang.EnUs, "hero.live_one") => "Mirroring · {0} → {1}",

        (Lang.ZhCn, "hero.live_many") => "正在跟播 · {0} → {1} 台设备同时出声",
        (Lang.ZhTw, "hero.live_many") => "正在跟播 · {0} → {1} 台裝置同時出聲",
        (Lang.EnUs, "hero.live_many") => "Mirroring · {0} → {1} devices simultaneously",

        (Lang.ZhCn, "hero.check") => "设备状态需要确认",
        (Lang.ZhTw, "hero.check") => "裝置狀態需要確認",
        (Lang.EnUs, "hero.check") => "Check device selection",

        (Lang.ZhCn, "label.source") => "听哪台",
        (Lang.ZhTw, "label.source") => "聽哪台",
        (Lang.EnUs, "label.source") => "Source",

        (Lang.ZhCn, "pick.dest") => "请选择要同步出声的耳机或音箱",
        (Lang.ZhTw, "pick.dest") => "請選擇要同步出聲的耳機或喇叭",
        (Lang.EnUs, "pick.dest") => "Select a headset or speaker to mirror to",

        (Lang.ZhCn, "pick.src") => "请选择原播放设备",
        (Lang.ZhTw, "pick.src") => "請選擇原播放裝置",
        (Lang.EnUs, "pick.src") => "Select source playback device",

        (Lang.ZhCn, "swap") => "对调设备",
        (Lang.ZhTw, "swap") => "對調裝置",
        (Lang.EnUs, "swap") => "Swap",

        (Lang.ZhCn, "targets.title") => "跟播到这些设备",
        (Lang.ZhTw, "targets.title") => "跟播到這些裝置",
        (Lang.EnUs, "targets.title") => "Mirror Targets",

        (Lang.ZhCn, "targets.add") => "添加设备",
        (Lang.ZhTw, "targets.add") => "新增裝置",
        (Lang.EnUs, "targets.add") => "Add device",

        (Lang.ZhCn, "target.remove_tip") => "移除此设备",
        (Lang.ZhTw, "target.remove_tip") => "移除此裝置",
        (Lang.EnUs, "target.remove_tip") => "Remove target",

        (Lang.ZhCn, "target.mute_tip") => "静音 / 恢复此设备",
        (Lang.ZhTw, "target.mute_tip") => "靜音 / 恢復此裝置",
        (Lang.EnUs, "target.mute_tip") => "Mute / unmute this device",

        (Lang.ZhCn, "tstate.pick") => "待选择",
        (Lang.ZhTw, "tstate.pick") => "待選擇",
        (Lang.EnUs, "tstate.pick") => "Not set",

        (Lang.ZhCn, "tstate.ready") => "就绪",
        (Lang.ZhTw, "tstate.ready") => "就緒",
        (Lang.EnUs, "tstate.ready") => "Ready",

        (Lang.ZhCn, "tstate.live") => "同步中",
        (Lang.ZhTw, "tstate.live") => "同步中",
        (Lang.EnUs, "tstate.live") => "Live",

        (Lang.ZhCn, "tstate.muted") => "已静音",
        (Lang.ZhTw, "tstate.muted") => "已靜音",
        (Lang.EnUs, "tstate.muted") => "Muted",

        (Lang.ZhCn, "tstate.same") => "同源冲突",
        (Lang.ZhTw, "tstate.same") => "同源衝突",
        (Lang.EnUs, "tstate.same") => "Same as src",

        (Lang.ZhCn, "tstate.dup") => "重复设备",
        (Lang.ZhTw, "tstate.dup") => "重複裝置",
        (Lang.EnUs, "tstate.dup") => "Duplicate",

        (Lang.ZhCn, "tstate.offline") => "已断开",
        (Lang.ZhTw, "tstate.offline") => "已中斷",
        (Lang.EnUs, "tstate.offline") => "Offline",

        (Lang.ZhCn, "tstate.busy") => "被占用",
        (Lang.ZhTw, "tstate.busy") => "被佔用",
        (Lang.EnUs, "tstate.busy") => "Busy",

        (Lang.ZhCn, "start") => "开始跟播",
        (Lang.ZhTw, "start") => "開始跟播",
        (Lang.EnUs, "start") => "Start mirroring",

        (Lang.ZhCn, "start_many") => "开始跟播（{0} 台设备同时出声）",
        (Lang.ZhTw, "start_many") => "開始跟播（{0} 台裝置同時出聲）",
        (Lang.EnUs, "start_many") => "Start mirroring ({0} devices)",

        (Lang.ZhCn, "stop") => "停止跟播",
        (Lang.ZhTw, "stop") => "停止跟播",
        (Lang.EnUs, "stop") => "Stop mirroring",

        (Lang.ZhCn, "cancel_connect") => "取消连接",
        (Lang.ZhTw, "cancel_connect") => "取消連線",
        (Lang.EnUs, "cancel_connect") => "Cancel",

        (Lang.ZhCn, "hint.ready") => "点上方按钮即可同步出声；运行中也可以随时点「添加设备」热增删输出",
        (Lang.ZhTw, "hint.ready") => "點上方按鈕即可同步出聲；執行中也可以隨時點「新增裝置」熱增刪輸出",
        (Lang.EnUs, "hint.ready") => "Click above to mirror — you can also add or remove devices live without stopping",

        (Lang.ZhCn, "hint.need_dest") => "上面默认跟着系统播放设备走，在下方选 1 台或多台跟播设备后即可开始",
        (Lang.ZhTw, "hint.need_dest") => "上面預設跟著系統播放裝置走，在下方選 1 台或多台跟播裝置後即可開始",
        (Lang.EnUs, "hint.need_dest") => "Source follows your default output — pick 1 or more target devices below to begin",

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

        (Lang.ZhCn, "badge.live_one") => "正在跟播",
        (Lang.ZhTw, "badge.live_one") => "正在跟播",
        (Lang.EnUs, "badge.live_one") => "Mirroring",

        (Lang.ZhCn, "badge.live_many") => "跟播 {0} 台",
        (Lang.ZhTw, "badge.live_many") => "跟播 {0} 台",
        (Lang.EnUs, "badge.live_many") => "Live ({0})",

        (Lang.ZhCn, "badge.check") => "需检查",
        (Lang.ZhTw, "badge.check") => "需檢查",
        (Lang.EnUs, "badge.check") => "Check",

        (Lang.ZhCn, "guide.title") => "使用说明",
        (Lang.ZhTw, "guide.title") => "使用說明",
        (Lang.EnUs, "guide.title") => "How it works",

        (Lang.ZhCn, "guide.body") => "通过 SonicRoute 宿主端点环回实时取流，以 WASAPI 共享模式同步输出到所选的一台或多台跟播设备；每台设备拥有独立缓冲与音量，互不拖累。不修改系统默认设备或应用路由，不录音、不写硬盘、不联网；关闭窗口后可在后台继续运行，停用插件或退出 SonicRoute 即停止。请勿把两台设备互相对跟，避免回声环路。",
        (Lang.ZhTw, "guide.body") => "透過 SonicRoute 宿主端點環回即時取流，以 WASAPI 共用模式同步輸出至所選的一台或多台跟播裝置；每台裝置擁有獨立緩衝與音量，互不拖累。不修改系統預設裝置或應用程式路由，不錄音、不寫硬碟、不聯網；關閉視窗後可在背景繼續執行，停用外掛或結束 SonicRoute 即停止。請勿把兩台裝置互相對跟，避免回聲環路。",
        (Lang.EnUs, "guide.body") => "Captures playback via SonicRoute endpoint loopback and streams in WASAPI shared mode to one or more target devices simultaneously, each with its own independent buffer and volume. Does not change system defaults or app routes, never records or uses network, keeps running in the background after closing the window, and stops when disabled or SonicRoute exits.",

        (Lang.ZhCn, "refresh") => "刷新状态",
        (Lang.ZhTw, "refresh") => "重新整理",
        (Lang.EnUs, "refresh") => "Refresh",

        (Lang.ZhCn, "dev.sys_default") => "默认设备",
        (Lang.ZhTw, "dev.sys_default") => "預設裝置",
        (Lang.EnUs, "dev.sys_default") => "Default output",

        (Lang.ZhCn, "dev.disconnected_fmt") => "设备已断开（{0}），重新插上后会自动恢复",
        (Lang.ZhTw, "dev.disconnected_fmt") => "裝置已中斷（{0}），重新插上後會自動恢復",
        (Lang.EnUs, "dev.disconnected_fmt") => "Device disconnected ({0}); reconnect it to resume",

        (Lang.ZhCn, "dev.no_default") => "当前没有可用的系统默认播放设备",
        (Lang.ZhTw, "dev.no_default") => "目前沒有可用的系統預設播放裝置",
        (Lang.EnUs, "dev.no_default") => "No active system default playback device",

        (Lang.ZhCn, "err.same") => "请至少选择一台与「听哪台」不同的跟播设备",
        (Lang.ZhTw, "err.same") => "請至少選擇一台與「聽哪台」不同的跟播裝置",
        (Lang.EnUs, "err.same") => "Pick at least one target device different from the source",

        (Lang.ZhCn, "err.default_loop") => "系统默认设备切到了唯一跟播目标，已自动停止避免回声",
        (Lang.ZhTw, "err.default_loop") => "系統預設裝置切到了唯一跟播目標，已自動停止避免回聲",
        (Lang.EnUs, "err.default_loop") => "System default switched onto the only target — stopped to avoid echo",

        (Lang.ZhCn, "err.all_targets_lost") => "所有跟播设备均已断开或被独占占用，已停止跟播",
        (Lang.ZhTw, "err.all_targets_lost") => "所有跟播裝置均已中斷或被獨佔佔用，已停止跟播",
        (Lang.EnUs, "err.all_targets_lost") => "All target devices disconnected or busy — mirroring stopped",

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
        (Lang.EnUs, "err.device_in_use") => "Target device is busy in exclusive mode",

        (Lang.ZhCn, "err.save_failed") => "无法保存选择",
        (Lang.ZhTw, "err.save_failed") => "無法儲存選擇",
        (Lang.EnUs, "err.save_failed") => "Failed to save settings",

        (Lang.ZhCn, "msg.waiting_tap") => "正在请求宿主建立后台端点音频流…",
        (Lang.ZhTw, "msg.waiting_tap") => "正在請求宿主建立背景端點音訊串流…",
        (Lang.EnUs, "msg.waiting_tap") => "Requesting host background endpoint stream...",

        (Lang.ZhCn, "msg.changed") => "已更换原播放设备，点上方「开始跟播」即可继续",
        (Lang.ZhTw, "msg.changed") => "已更換原播放裝置，點上方「開始跟播」即可繼續",
        (Lang.EnUs, "msg.changed") => "Source changed — click Start mirroring to continue",

        (Lang.ZhCn, "msg.start_fail_prefix") => "启动失败 · ",
        (Lang.ZhTw, "msg.start_fail_prefix") => "啟動失敗 · ",
        (Lang.EnUs, "msg.start_fail_prefix") => "Start failed · ",

        (Lang.ZhCn, "msg.stop_prefix") => "已停止 · ",
        (Lang.ZhTw, "msg.stop_prefix") => "已停止 · ",
        (Lang.EnUs, "msg.stop_prefix") => "Stopped · ",

        (Lang.ZhCn, "telemetry.fmt") => "✓ 同步中（{0} 台输出）· 缓冲 {1:F0} ms · 宿主丢帧 {2} · 重置 {3}",
        (Lang.ZhTw, "telemetry.fmt") => "✓ 同步中（{0} 台輸出）· 緩衝 {1:F0} ms · 宿主掉幀 {2} · 重置 {3}",
        (Lang.EnUs, "telemetry.fmt") => "✓ Syncing ({0} outputs) · Buffer {1:F0} ms · Host drops {2} · Resets {3}",

        (Lang.ZhCn, "telemetry.wait") => "已连接（{0} 台输出就绪）· 原设备播放声音后自动同步出声",
        (Lang.ZhTw, "telemetry.wait") => "已連線（{0} 台輸出就緒）· 原裝置播放聲音後自動同步出聲",
        (Lang.EnUs, "telemetry.wait") => "Connected ({0} outputs armed) · Plays automatically once source emits sound",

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

internal sealed class TargetConfig
{
    internal string DeviceId;
    internal int GainPercent;
    internal bool Muted;

    internal TargetConfig(string deviceId, int gainPercent = 100, bool muted = false)
    {
        DeviceId = deviceId;
        GainPercent = Math.Clamp(gainPercent, 0, 200);
        Muted = muted;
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

// Single-producer -> multi-consumer mirror engine:
// Reads host audio.tap ring ONCE and fans out to N independent per-device FloatRing + WASAPI render threads.
// Supports live hot-add/hot-remove of targets and per-device fault isolation (1 unplugged device never stops the rest).
internal sealed class Mirror : IDisposable
{
    sealed class OutputBranch : IDisposable
    {
        internal readonly string DeviceId;
        internal readonly FloatRing Ring;
        readonly NativeOutput render;
        int gainPercent;
        int muted;
        Exception? fault;

        internal OutputBranch(string deviceId, BufferProfile profile, int gain, bool isMuted, Action<OutputBranch, Exception> onFault)
        {
            DeviceId = deviceId;
            Ring = new FloatRing(profile);
            gainPercent = Math.Clamp(gain, 0, 200);
            muted = isMuted ? 1 : 0;
            render = new NativeOutput(deviceId, Ring, profile, EffectiveGain, ex =>
            {
                if (Interlocked.CompareExchange(ref fault, ex, null) == null)
                    onFault(this, ex);
            });
        }

        internal void Start() => render.Start();
        internal Exception? Fault => Volatile.Read(ref fault);
        internal bool IsAlive => Fault == null;
        internal float Peak => IsAlive && Volatile.Read(ref muted) == 0 ? Ring.Peak : 0f;
        internal double BufferedMs => Ring.BufferedMs;
        internal long Overflows => Ring.Overflows;

        internal void SetGain(int percent, bool isMuted)
        {
            Volatile.Write(ref gainPercent, Math.Clamp(percent, 0, 200));
            Volatile.Write(ref muted, isMuted ? 1 : 0);
        }

        float EffectiveGain() => Volatile.Read(ref muted) != 0 ? 0f : Volatile.Read(ref gainPercent) / 100f;

        public void Dispose()
        {
            try { render.Dispose(); } catch { }
        }
    }

    readonly CancellationTokenSource cancel = new();
    readonly object gate = new();
    readonly BufferProfile profile;
    readonly Action onWake;
    readonly Dictionary<string, OutputBranch> branches = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, Exception> branchErrors = new(StringComparer.OrdinalIgnoreCase);
    volatile OutputBranch[] snapshot = [];

    string sourceId = "";
    Exception? sourceFault;
    int received;
    long hostDrops;
    Task? consumer;

    internal Mirror(BufferProfile profile, Action onWake)
    {
        this.profile = profile;
        this.onWake = onWake;
    }

    internal bool Received => Volatile.Read(ref received) != 0;
    internal long HostDrops => Interlocked.Read(ref hostDrops);
    internal Exception? SourceFault => Volatile.Read(ref sourceFault);

    internal int ActiveBranchCount
    {
        get
        {
            var arr = snapshot;
            int alive = 0;
            for (int i = 0; i < arr.Length; i++) if (arr[i].IsAlive) alive++;
            return alive;
        }
    }

    internal (double MaxBufferedMs, long TotalOverflows) AggregateStats()
    {
        var arr = snapshot;
        double maxMs = 0;
        long overflows = 0;
        for (int i = 0; i < arr.Length; i++)
        {
            if (!arr[i].IsAlive) continue;
            double ms = arr[i].BufferedMs;
            if (ms > maxMs) maxMs = ms;
            overflows += arr[i].Overflows;
        }
        return (maxMs, overflows);
    }

    internal float PeakFor(string deviceId)
    {
        if (string.IsNullOrEmpty(deviceId)) return 0f;
        var arr = snapshot;
        for (int i = 0; i < arr.Length; i++)
            if (string.Equals(arr[i].DeviceId, deviceId, StringComparison.OrdinalIgnoreCase))
                return arr[i].Peak;
        return 0f;
    }

    internal bool IsRunning(string deviceId)
    {
        if (string.IsNullOrEmpty(deviceId)) return false;
        var arr = snapshot;
        for (int i = 0; i < arr.Length; i++)
            if (string.Equals(arr[i].DeviceId, deviceId, StringComparison.OrdinalIgnoreCase))
                return arr[i].IsAlive;
        return false;
    }

    internal Exception? ErrorFor(string deviceId)
    {
        if (string.IsNullOrEmpty(deviceId)) return null;
        lock (gate)
            return branchErrors.TryGetValue(deviceId, out var ex) ? ex : null;
    }

    internal void SetTargetGain(string deviceId, int gainPercent, bool isMuted)
    {
        if (string.IsNullOrEmpty(deviceId)) return;
        var arr = snapshot;
        for (int i = 0; i < arr.Length; i++)
        {
            if (string.Equals(arr[i].DeviceId, deviceId, StringComparison.OrdinalIgnoreCase))
            {
                arr[i].SetGain(gainPercent, isMuted);
                return;
            }
        }
    }

    internal void Start(string srcId, IReadOnlyList<TargetConfig> targets, string mapName, string signalName)
    {
        if (string.IsNullOrWhiteSpace(srcId) || !CoreAudio.IsActive(srcId))
            throw new IOException("Selected source device disconnected");

        sourceId = srcId;
        SyncTargets(targets);
        if (ActiveBranchCount == 0)
        {
            Exception? firstErr;
            lock (gate) firstErr = branchErrors.Values.FirstOrDefault();
            throw firstErr ?? new IOException("No active target playback device available");
        }

        var map = MemoryMappedFile.OpenExisting(mapName, MemoryMappedFileRights.ReadWrite);
        EventWaitHandle? signal = null;
        MemoryMappedViewAccessor? view = null;
        try
        {
            signal = EventWaitHandle.OpenExisting(signalName);
            view = map.CreateViewAccessor(0, Ring.Bytes, MemoryMappedFileAccess.ReadWrite);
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
            DisposeAllBranches();
            throw;
        }
    }

    // Live hot-add, hot-remove, gain sync, and auto-reattach of reconnected targets without disturbing running branches!
    internal void SyncTargets(IReadOnlyList<TargetConfig> desired)
    {
        var desiredMap = new Dictionary<string, TargetConfig>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < desired.Count; i++)
        {
            var t = desired[i];
            if (string.IsNullOrWhiteSpace(t.DeviceId)) continue;
            if (string.Equals(t.DeviceId, sourceId, StringComparison.OrdinalIgnoreCase)) continue;
            desiredMap.TryAdd(t.DeviceId, t);
        }

        var toDispose = new List<OutputBranch>();
        var toStart = new List<TargetConfig>();

        lock (gate)
        {
            foreach (var key in branches.Keys.ToArray())
            {
                var br = branches[key];
                if (!desiredMap.TryGetValue(key, out var cfg) || !br.IsAlive)
                {
                    branches.Remove(key);
                    toDispose.Add(br);
                    if (!desiredMap.ContainsKey(key)) branchErrors.Remove(key);
                }
                else
                {
                    br.SetGain(cfg.GainPercent, cfg.Muted);
                }
            }
            foreach (var key in branchErrors.Keys.ToArray())
                if (!desiredMap.ContainsKey(key)) branchErrors.Remove(key);

            foreach (var (id, cfg) in desiredMap)
            {
                if (!branches.ContainsKey(id))
                    toStart.Add(cfg);
            }
            snapshot = branches.Values.ToArray();
        }

        foreach (var old in toDispose) old.Dispose();

        foreach (var cfg in toStart)
        {
            if (cancel.IsCancellationRequested) break;
            if (!CoreAudio.IsActive(cfg.DeviceId))
            {
                lock (gate) branchErrors[cfg.DeviceId] = new COMException("Device disconnected", CoreAudio.AudclntDeviceInvalidated);
                continue;
            }
            var branch = new OutputBranch(cfg.DeviceId, profile, cfg.GainPercent, cfg.Muted, OnBranchFault);
            try
            {
                branch.Start();
                lock (gate)
                {
                    branchErrors.Remove(cfg.DeviceId);
                    branches[cfg.DeviceId] = branch;
                    snapshot = branches.Values.ToArray();
                }
            }
            catch (Exception ex)
            {
                branch.Dispose();
                lock (gate) branchErrors[cfg.DeviceId] = ex;
            }
        }
    }

    void OnBranchFault(OutputBranch br, Exception ex)
    {
        if (cancel.IsCancellationRequested) return;
        lock (gate)
        {
            if (branches.TryGetValue(br.DeviceId, out var cur) && ReferenceEquals(cur, br))
            {
                branches.Remove(br.DeviceId);
                snapshot = branches.Values.ToArray();
            }
            branchErrors[br.DeviceId] = ex;
        }
        Task.Run(() => br.Dispose());
        onWake();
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
                        var span = scratch.AsSpan(0, samples);
                        var arr = snapshot;
                        for (int i = 0; i < arr.Length; i++)
                            if (arr[i].IsAlive) arr[i].Ring.Write(span);
                        if (Interlocked.Exchange(ref received, 1) == 0) onWake();
                    }
                    if (WaitHandle.WaitAny(wait, 100) == 0) break;
                }
            }
            finally { view.SafeMemoryMappedViewHandle.ReleasePointer(); }
        }
        catch (Exception e)
        {
            if (!cancel.IsCancellationRequested && Interlocked.CompareExchange(ref sourceFault, e, null) == null)
                onWake();
        }
    }

    void DisposeAllBranches()
    {
        OutputBranch[] all;
        lock (gate)
        {
            all = branches.Values.ToArray();
            branches.Clear();
            snapshot = [];
        }
        for (int i = 0; i < all.Length; i++) all[i].Dispose();
    }

    public void Dispose()
    {
        cancel.Cancel();
        try { consumer?.Wait(350); } catch { }
        DisposeAllBranches();
        cancel.Dispose();
    }
}

internal sealed class App(Stream pipe)
{
    const string ViewId = "endpoint";
    const string Sink = "tap";
    const int MaxTargets = 6;
    const int AnimationGuardMs = 240;

    readonly StreamReader input = new(pipe, new UTF8Encoding(false), false, 4096, true);
    readonly StreamWriter output = new(pipe, new UTF8Encoding(false), 4096, true) { AutoFlush = true, NewLine = "\n" };
    readonly AsyncSignal wake = new();

    // Out-of-the-box default: Source follows system default playback device; 1 target slot ready to pick (can add up to 6!).
    string a = CoreAudio.SystemDefaultRenderId;
    readonly List<TargetConfig> targets = [new TargetConfig("")];
    string dir = "";
    BufferProfile preset = BufferProfile.Balanced;
    Strings.Lang lang = Strings.Lang.ZhCn;
    bool registered;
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
    string lastPatchedStatusLine = "";
    string lastPatchedBadge = "";
    readonly double[] lastPatchedPeaks = new double[MaxTargets];
    readonly string[] lastPatchedTargetStates = new string[MaxTargets];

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
        targets.Clear();
        try
        {
            if (dir.Length > 0)
            {
                var p = Path.Combine(dir, "selection.json");
                if (File.Exists(p) && new FileInfo(p).Length <= 32768)
                {
                    using var doc = JsonDocument.Parse(File.ReadAllText(p));
                    var root = doc.RootElement;
                    string savedA = Str(root, "a");
                    a = string.IsNullOrWhiteSpace(savedA) ? CoreAudio.SystemDefaultRenderId : savedA;
                    preset = BufferProfile.Parse(Str(root, "preset"));

                    if (root.TryGetProperty("targets", out var arr) && arr.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var item in arr.EnumerateArray())
                        {
                            if (item.ValueKind != JsonValueKind.Object) continue;
                            targets.Add(new TargetConfig(
                                Str(item, "id"),
                                IntVal(item, "gain", 100),
                                BoolVal(item, "muted", false)));
                            if (targets.Count >= MaxTargets) break;
                        }
                    }
                    else
                    {
                        // Seamless migration from legacy single-target selection.json
                        string legacyB = Str(root, "b");
                        int legacyGain = IntVal(root, "gain", 100);
                        bool legacyMuted = BoolVal(root, "muted", false);
                        targets.Add(new TargetConfig(legacyB, legacyGain, legacyMuted));
                    }
                }
            }
        }
        catch
        {
            a = CoreAudio.SystemDefaultRenderId;
            preset = BufferProfile.Balanced;
            targets.Clear();
        }
        if (targets.Count == 0) targets.Add(new TargetConfig(""));
    }

    bool Save()
    {
        try
        {
            if (dir.Length == 0) return false;
            var p = Path.Combine(dir, "selection.json");
            var targetList = targets.Select(t => J(("id", t.DeviceId), ("gain", t.GainPercent), ("muted", t.Muted))).ToArray();
            var primary = targets[0];
            var payload = Wire.Encode(J(
                ("a", a),
                ("b", primary.DeviceId),
                ("gain", primary.GainPercent),
                ("muted", primary.Muted),
                ("preset", preset.Id),
                ("targets", targetList)));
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

    readonly record struct TargetEval(bool Valid, string Name, string StateText, bool IsError);

    TargetEval[] EvaluateTargets(string concreteSourceId)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var evals = new TargetEval[targets.Count];
        bool live = engine != null;

        for (int i = 0; i < targets.Count; i++)
        {
            var t = targets[i];
            if (string.IsNullOrWhiteSpace(t.DeviceId))
            {
                evals[i] = new TargetEval(false, "", T("tstate.pick"), false);
                continue;
            }
            if (!seen.Add(t.DeviceId))
            {
                evals[i] = new TargetEval(false, t.DeviceId, T("tstate.dup"), true);
                continue;
            }
            if (concreteSourceId.Length > 0 && string.Equals(t.DeviceId, concreteSourceId, StringComparison.OrdinalIgnoreCase))
            {
                evals[i] = new TargetEval(false, t.DeviceId, T("tstate.same"), true);
                continue;
            }

            if (live)
            {
                if (engine!.IsRunning(t.DeviceId))
                {
                    var (_, nm) = CoreAudio.Describe(t.DeviceId);
                    evals[i] = new TargetEval(true, nm.Length > 0 ? nm : t.DeviceId, t.Muted ? T("tstate.muted") : T("tstate.live"), false);
                    continue;
                }
                if (engine.ErrorFor(t.DeviceId) is { } brErr)
                {
                    bool busy = brErr is COMException ce && ce.HResult == CoreAudio.AudclntDeviceInUse;
                    evals[i] = new TargetEval(false, t.DeviceId, busy ? T("tstate.busy") : T("tstate.offline"), true);
                    continue;
                }
            }

            var (ok, name) = CoreAudio.Describe(t.DeviceId);
            string disp = name.Length > 0 ? name : t.DeviceId;
            if (!ok)
                evals[i] = new TargetEval(false, disp, T("tstate.offline"), true);
            else
                evals[i] = new TargetEval(true, disp, t.Muted ? T("tstate.muted") : T("tstate.ready"), false);
        }
        return evals;
    }

    static string ShortName(string name) => name.Length <= 18 ? name : name[..17] + "…";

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
        int liveCount = engine.ActiveBranchCount;
        if (!engine.Received) return F("telemetry.wait", liveCount);
        var (bufMs, overflows) = engine.AggregateStats();
        return string.Format(CultureInfo.InvariantCulture, T("telemetry.fmt"), liveCount, bufMs, engine.HostDrops, overflows);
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
        var evals = EvaluateTargets(src.ConcreteId);

        int validCount = 0;
        int pickedCount = 0;
        int firstValidIdx = -1;
        bool anyTargetErr = false;
        for (int i = 0; i < evals.Length; i++)
        {
            if (targets[i].DeviceId.Length > 0) pickedCount++;
            if (evals[i].Valid)
            {
                validCount++;
                if (firstValidIdx < 0) firstValidIdx = i;
            }
            if (evals[i].IsError) anyTargetErr = true;
        }
        int liveOutputs = active ? engine!.ActiveBranchCount : validCount;

        string badgeText = active
            ? (!engine!.Received ? T("badge.waiting") : liveOutputs > 1 ? F("badge.live_many", liveOutputs) : T("badge.live_one"))
            : waiting ? T("badge.connecting")
            : (statusFailed || src.Warning.Length > 0 || (pickedCount > 0 && validCount == 0)) ? T("badge.check")
            : T("badge.idle");
        bool badgeIdle = !active;

        string heroTitle = active
            ? (liveOutputs == 1 && firstValidIdx >= 0
                ? F("hero.live_one", ShortName(src.Name), ShortName(evals[firstValidIdx].Name))
                : F("hero.live_many", ShortName(src.Name), liveOutputs))
            : waiting ? T("hero.connecting")
            : pickedCount == 0 ? T("hero.need_dest")
            : (src.Active && validCount > 0)
                ? (validCount == 1
                    ? F("hero.ready_one", ShortName(src.Name), ShortName(evals[firstValidIdx].Name))
                    : F("hero.ready_many", ShortName(src.Name), validCount))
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
        else if (src.Warning.Length > 0)
        {
            statusLine = src.Warning;
            statusIsErr = true;
        }
        else if (pickedCount > 0 && validCount == 0)
        {
            statusLine = anyTargetErr ? T("err.same") : T("hint.need_dest");
            statusIsErr = anyTargetErr;
        }
        else if (pickedCount == 0)
        {
            statusLine = T("hint.need_dest");
            statusIsErr = false;
        }
        else
        {
            statusLine = T("hint.ready");
            statusIsErr = false;
        }

        string toggleBtn = active
            ? T("stop")
            : waiting ? T("cancel_connect")
            : validCount > 1 ? F("start_many", validCount) : T("start");
        bool toggleDisabled = !active && !waiting && (!tapSupported || !src.Active || validCount == 0);
        bool swapDisabled = targets.Count != 1 || targets[0].DeviceId.Length == 0 || !src.Active;

        lastPatchedStatusLine = statusLine;
        lastPatchedBadge = badgeText;

        var map = J(
            ("status_badge", badgeText),
            ("badge_idle", badgeIdle),
            ("hero_title", heroTitle),
            ("source_id", a.Length > 0 ? a : T("pick.src")),
            ("swap_disabled", swapDisabled),
            ("toggle_btn", toggleBtn),
            ("toggle_disabled", toggleDisabled),
            ("status_line", statusLine),
            ("status_is_err", statusIsErr),
            ("preset", PresetLabel(preset)));

        for (int i = 0; i < targets.Count; i++)
        {
            var t = targets[i];
            var ev = evals[i];
            double pk = active && !t.Muted ? Math.Round(engine!.PeakFor(t.DeviceId), 3) : 0;
            lastPatchedPeaks[i] = pk;
            lastPatchedTargetStates[i] = ev.StateText;

            map[$"t{i}_dev"] = t.DeviceId.Length > 0 ? t.DeviceId : T("pick.dest");
            map[$"t{i}_gain"] = t.GainPercent;
            map[$"t{i}_gain_lbl"] = t.Muted ? T("muted") : $"{t.GainPercent}%";
            map[$"t{i}_is_100"] = t.GainPercent == 100;
            map[$"t{i}_muted"] = t.Muted;
            map[$"t{i}_peak"] = pk;
            map[$"t{i}_state"] = ev.StateText;
            map[$"t{i}_err"] = ev.IsError;
        }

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
                ("width", 96), ("height", 24),
                ("style", J(
                    ("fontSize", 11),
                    ("radius", 12),
                    ("color", "@accent"),
                    ("background", "@nav.selected"),
                    ("selected", J(("background", "@surface.alt"))),
                    ("transition", 180))))
        }));

    object SourceCard()
    {
        var rows = new List<(object, int)>
        {
            (J(("type", "row"), ("height", 26), ("gap", 10), ("align", "center"), ("children", new object[]
            {
                J(("type", "section_header"), ("id", "hero_header"), ("icon", "Speaker"), ("$bind", "hero_title"),
                    ("weight", 1), ("height", 26)),
                J(("type", "secondary_button"), ("id", "swap"), ("icon", "Switch"), ("text", T("swap")),
                    ("disabled", "swap_disabled"), ("onClick", "swap"),
                    ("width", 102), ("height", 26), ("style", J(("fontSize", 12), ("radius", 6))))
            })), 26),

            (J(("type", "row"), ("height", 34), ("gap", 8), ("align", "center"), ("children", new object[]
            {
                J(("type", "icon"), ("icon", "Speaker"), ("width", 16), ("height", 16),
                    ("style", J(("color", "@accent")))),
                J(("type", "text"), ("text", T("label.source")), ("width", 58), ("height", 34),
                    ("style", J(("fontSize", 12.5), ("color", "@text.secondary")))),
                J(("type", "device_picker"), ("id", "source"), ("flow", "render"), ("includeDefault", true),
                    ("weight", 1), ("height", 32), ("$bind", "source_id"), ("onChange", "source"))
            })), 34),

            (J(("type", "column"), ("height", 48), ("padding", 8),
                ("style", J(("background", "@surface.alt"), ("border", "@border"), ("stroke", 1), ("radius", 8))),
                ("children", new object[]
                {
                    J(("type", "spectrum"), ("id", "live_spectrum"), ("source", "$meter_src"),
                        ("bands", 32), ("scale", "log"), ("height", 32),
                        ("style", J(("accent", "@accent"))))
                })), 48),

            (J(("type", "accent_button"), ("id", "toggle"), ("icon", "Play"),
                ("$bind", "toggle_btn"), ("disabled", "toggle_disabled"), ("onClick", "toggle"),
                ("height", 40), ("style", J(("fontSize", 13.5), ("radius", 8)))), 40),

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

    object TargetsCard()
    {
        string[] presetLabels = [T("preset.low"), T("preset.balanced"), T("preset.stable")];
        var tabsStyle = J(("transition", 180), ("fontSize", 12));
        string headerTitle = $"{T("targets.title")} ({targets.Count})";

        var rows = new List<(object, int)>
        {
            (J(("type", "row"), ("height", 28), ("gap", 8), ("align", "center"), ("children", new object[]
            {
                J(("type", "section_header"), ("icon", "Headphones"), ("text", headerTitle), ("weight", 1), ("height", 28)),
                J(("type", "secondary_button"), ("id", "add_target"), ("icon", "Plus"), ("text", T("targets.add")),
                    ("onClick", "add_target"), ("disabled", targets.Count >= MaxTargets),
                    ("width", 104), ("height", 28), ("style", J(("fontSize", 12), ("radius", 6))))
            })), 28)
        };

        // Each target sits in a clean, airy SonicRoute @surface.alt sub-tile with its own picker, volume slider, peak meter, mute & 100% reset!
        for (int i = 0; i < targets.Count; i++)
        {
            var tile = J(
                ("type", "column"),
                ("height", 84),
                ("padding", 10),
                ("gap", 6),
                ("style", J(("background", "@surface.alt"), ("border", "@border"), ("stroke", 1), ("radius", 8))),
                ("children", new object[]
                {
                    J(("type", "row"), ("height", 32), ("gap", 6), ("align", "center"), ("children", new object[]
                    {
                        J(("type", "icon"), ("icon", "Headphones"), ("width", 15), ("height", 15),
                            ("style", J(("color", "@accent")))),
                        J(("type", "device_picker"), ("id", $"target_dev_{i}"), ("flow", "render"),
                            ("weight", 1), ("height", 32), ("$bind", $"t{i}_dev"), ("onChange", $"target_dev_{i}")),
                        J(("type", "text"), ("id", $"target_gain_lbl_{i}"), ("$bind", $"t{i}_gain_lbl"), ("selected", $"t{i}_muted"),
                            ("width", 52), ("height", 28), ("align", "right"), ("tabular-nums", true),
                            ("style", J(
                                ("fontSize", 12.5),
                                ("fontWeight", 600),
                                ("color", "@text.primary"),
                                ("selected", J(("color", "@fail"))),
                                ("transition", 150)))),
                        J(("type", "icon_button"), ("id", $"target_mute_{i}"), ("icon", "SpeakerMuted"),
                            ("text", T("target.mute_tip")), ("tooltip", T("target.mute_tip")),
                            ("selected", $"t{i}_muted"), ("onClick", $"target_mute_{i}"), ("width", 30), ("height", 30)),
                        J(("type", "secondary_button"), ("id", $"target_reset_{i}"), ("text", T("reset")),
                            ("disabled", $"t{i}_is_100"), ("onClick", $"target_reset_{i}"),
                            ("width", 50), ("height", 28), ("style", J(("fontSize", 11.5), ("radius", 6)))),
                        J(("type", "icon_button"), ("id", $"target_del_{i}"), ("icon", "Close"),
                            ("text", T("target.remove_tip")), ("tooltip", T("target.remove_tip")),
                            ("disabled", targets.Count <= 1), ("onClick", $"target_del_{i}"), ("width", 28), ("height", 28))
                    })),
                    J(("type", "row"), ("height", 26), ("gap", 8), ("align", "center"), ("children", new object[]
                    {
                        J(("type", "volume_slider"), ("id", $"target_gain_{i}"), ("min", 0), ("max", 200), ("step", 1),
                            ("$bind", $"t{i}_gain"), ("peak", $"t{i}_peak"), ("weight", 1), ("height", 26),
                            ("onChange", $"target_gain_{i}"), ("style", J(("transition", 100)))),
                        J(("type", "text"), ("id", $"target_state_{i}"), ("$bind", $"t{i}_state"), ("selected", $"t{i}_err"),
                            ("width", 66), ("height", 22), ("align", "right"),
                            ("style", J(
                                ("fontSize", 11.5),
                                ("color", "@text.secondary"),
                                ("selected", J(("color", "@fail"))),
                                ("transition", 150))))
                    }))
                }));
            rows.Add((tile, 84));
        }

        rows.Add((J(("type", "divider"), ("height", 1)), 1));
        rows.Add((J(("type", "row"), ("height", 30), ("gap", 10), ("align", "center"), ("children", new object[]
        {
            J(("type", "text"), ("text", T("buffer")), ("width", 66), ("height", 30),
                ("style", J(("fontSize", 12.5), ("color", "@text.secondary")))),
            J(("type", "tabs"), ("id", "preset"), ("weight", 1), ("height", 30),
                ("$bind", "preset"), ("options", presetLabels), ("onChange", "preset"), ("style", tabsStyle))
        })), 30));

        return NativeCard(rows);
    }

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

    // Full structural mount: ONLY called on initial configure, language switch, or target slot added/removed!
    async Task View()
    {
        meterSyncDueAt = 0;
        var state = BuildStateMap(includeMeter: true);

        // Always-visible bottom explanation (no collapsible / no "展开说明" button!) + Refresh action.
        var nodes = new List<object>
        {
            PageHeader(),
            SourceCard(),
            TargetsCard(),
            J(("type", "row"), ("height", 26), ("gap", 8), ("align", "center"), ("children", new object[]
            {
                J(("type", "icon"), ("icon", "Info"), ("width", 14), ("height", 14),
                    ("style", J(("color", "@text.secondary")))),
                J(("type", "text"), ("text", T("guide.title")), ("weight", 1), ("height", 26),
                    ("style", J(("fontSize", 12.5), ("fontWeight", 600), ("color", "@text.secondary")))),
                J(("type", "secondary_button"), ("id", "refresh"), ("icon", "Refresh"), ("text", T("refresh")),
                    ("onClick", "refresh"), ("width", 96), ("height", 26), ("style", J(("fontSize", 12), ("radius", 6))))
            })),
            J(("type", "text"), ("id", "guide_body"), ("autoHeight", true), ("text", T("guide.body")), ("wrap", true),
                ("style", J(("fontSize", 12), ("color", "@text.secondary"))))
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

    // Animation-preserving in-place state patch: updates ALL bound controls without destroying animations or scroll!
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
        int liveOutputs = engine.ActiveBranchCount;
        string statusLine = FormatLiveStatusLine();
        string badgeText = !engine.Received
            ? T("badge.waiting")
            : liveOutputs > 1 ? F("badge.live_many", liveOutputs) : T("badge.live_one");

        bool anyChange = statusLine != lastPatchedStatusLine || badgeText != lastPatchedBadge;
        var patch = J(
            ("status_line", statusLine),
            ("status_is_err", false),
            ("status_badge", badgeText),
            ("badge_idle", false));

        for (int i = 0; i < targets.Count; i++)
        {
            var t = targets[i];
            double pk = !t.Muted ? Math.Round(engine.PeakFor(t.DeviceId), 3) : 0;
            if (Math.Abs(pk - lastPatchedPeaks[i]) >= 0.005)
            {
                lastPatchedPeaks[i] = pk;
                patch[$"t{i}_peak"] = pk;
                anyChange = true;
            }
        }

        if (!anyChange) return;
        lastPatchedStatusLine = statusLine;
        lastPatchedBadge = badgeText;
        await Send(J(("type", "ui.patch_state"), ("id", ViewId), ("ui", patch)));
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
            var candidate = new Mirror(preset, () => wake.Set());
            engine = candidate;
            candidate.Start(pendingTapSourceId, targets, opening.Map, opening.Signal);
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
            if (!src.Active)
            {
                await StopTap("err.device_lost", failed: true);
                await PatchStateAsync(syncMeter: true);
                return;
            }

            if (engine != null)
            {
                // Seamless default-device source switch while keeping all non-conflicting targets alive!
                if (IsSourceDefault() && !string.Equals(src.ConcreteId, activeTapSourceId, StringComparison.OrdinalIgnoreCase))
                {
                    bool anyValid = targets.Any(t =>
                        t.DeviceId.Length > 0 &&
                        !string.Equals(t.DeviceId, src.ConcreteId, StringComparison.OrdinalIgnoreCase) &&
                        CoreAudio.IsActive(t.DeviceId));
                    if (!anyValid)
                    {
                        await StopTap("err.default_loop", failed: true);
                        await PatchStateAsync(syncMeter: true);
                        return;
                    }
                    await StopTap("");
                    await BeginTap(src.ConcreteId);
                    await PatchStateAsync(syncMeter: true);
                    return;
                }

                // Hot-reattach reconnected targets or drop disconnected ones without interrupting healthy outputs!
                engine.SyncTargets(targets);
                if (engine.ActiveBranchCount == 0)
                {
                    await StopTap("err.all_targets_lost", failed: true);
                    await PatchStateAsync(syncMeter: true);
                    return;
                }
            }
        }
        await PatchStateAsync();
    }

    static bool TryParseIndexedNode(string node, string prefix, out int idx)
    {
        idx = -1;
        return node.StartsWith(prefix, StringComparison.Ordinal) &&
               int.TryParse(node.AsSpan(prefix.Length), NumberStyles.Integer, CultureInfo.InvariantCulture, out idx) &&
               idx >= 0;
    }

    async Task HandleUiEvent(JsonElement j)
    {
        string node = Str(j, "node"), verb = Str(j, "verb");

        if (verb == "change")
        {
            if (node == "source")
            {
                string value = Str(j, "value");
                if (string.IsNullOrWhiteSpace(value)) return;
                bool wasRunning = engine != null || request != null;
                if (wasRunning) await StopTap("msg.changed");
                else SetStatus("");
                a = value;
                if (!Save()) SetStatus("err.save_failed", failed: true);
                await PatchStateAsync(syncMeter: true);
                return;
            }

            if (TryParseIndexedNode(node, "target_dev_", out int devIdx) && devIdx < targets.Count)
            {
                string value = Str(j, "value");
                if (string.IsNullOrWhiteSpace(value)) return;
                targets[devIdx].DeviceId = value;
                SetStatus("");
                if (!Save()) SetStatus("err.save_failed", failed: true);
                if (engine != null)
                {
                    // Hot-swap ONLY this target branch while all other targets keep playing cleanly!
                    engine.SyncTargets(targets);
                    if (engine.ActiveBranchCount == 0)
                        await StopTap("err.same", failed: true);
                }
                await PatchStateAsync(syncMeter: true);
                return;
            }

            if (TryParseIndexedNode(node, "target_gain_", out int gainIdx) && gainIdx < targets.Count)
            {
                if (double.TryParse(Str(j, "value"), NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed))
                {
                    int next = Math.Clamp((int)Math.Round(parsed), 0, 200);
                    var t = targets[gainIdx];
                    if (next == t.GainPercent) return;
                    t.GainPercent = next;
                    engine?.SetTargetGain(t.DeviceId, t.GainPercent, t.Muted);
                    Save();
                    await Send(J(("type", "ui.patch_state"), ("id", ViewId),
                        ("ui", J(
                            ($"t{gainIdx}_gain", t.GainPercent),
                            ($"t{gainIdx}_gain_lbl", t.Muted ? T("muted") : $"{t.GainPercent}%"),
                            ($"t{gainIdx}_is_100", t.GainPercent == 100)))));
                }
                return;
            }

            if (node == "preset")
            {
                lastInteractiveAnimAt = Environment.TickCount64;
                var next = ParsePresetLabel(Str(j, "value"));
                if (next.Id == preset.Id) return;
                preset = next;
                Save();
                if (engine != null || request != null)
                    presetReconnectDueAt = Environment.TickCount64 + AnimationGuardMs;
                await PatchStateAsync(syncMeter: false);
                return;
            }
            return;
        }

        if (verb != "onClick") return;

        if (node == "add_target")
        {
            if (targets.Count >= MaxTargets) return;
            targets.Add(new TargetConfig(""));
            Save();
            await View(); // Row added -> structural refresh (running audio keeps playing uninterrupted!)
            return;
        }

        if (TryParseIndexedNode(node, "target_del_", out int delIdx) && delIdx < targets.Count && targets.Count > 1)
        {
            targets.RemoveAt(delIdx);
            Save();
            if (engine != null)
            {
                engine.SyncTargets(targets);
                if (engine.ActiveBranchCount == 0)
                    await StopTap("");
            }
            await View(); // Row removed -> structural refresh
            return;
        }

        if (TryParseIndexedNode(node, "target_mute_", out int muteIdx) && muteIdx < targets.Count)
        {
            lastInteractiveAnimAt = Environment.TickCount64;
            var t = targets[muteIdx];
            t.Muted = !t.Muted;
            engine?.SetTargetGain(t.DeviceId, t.GainPercent, t.Muted);
            Save();
            await PatchStateAsync(syncMeter: false);
            return;
        }

        if (TryParseIndexedNode(node, "target_reset_", out int resetIdx) && resetIdx < targets.Count)
        {
            lastInteractiveAnimAt = Environment.TickCount64;
            var t = targets[resetIdx];
            if (t.GainPercent == 100) return;
            t.GainPercent = 100;
            engine?.SetTargetGain(t.DeviceId, t.GainPercent, t.Muted);
            Save();
            await PatchStateAsync(syncMeter: false);
            return;
        }

        if (node == "swap")
        {
            var src = ResolveSource();
            if (targets.Count != 1 || targets[0].DeviceId.Length == 0 || !src.Active) return;
            bool wasRunning = engine != null || request != null;
            if (wasRunning) await StopTap("msg.changed");
            else SetStatus("");
            string nextTarget = src.ConcreteId;
            a = targets[0].DeviceId;
            targets[0].DeviceId = nextTarget;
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
        if (!curSrc.Active)
        {
            SetStatus("err.device_lost", failed: true);
            await PatchStateAsync();
            return;
        }
        var evals = EvaluateTargets(curSrc.ConcreteId);
        if (!evals.Any(e => e.Valid))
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
                        var evals = EvaluateTargets(curSrc.ConcreteId);
                        if (tapSupported && curSrc.Active && evals.Any(e => e.Valid))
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
                    if (engine.SourceFault is { } srcFault)
                    {
                        await StopTap("msg.stop_prefix", Strings.FriendlyError(lang, srcFault), failed: true);
                        await PatchStateAsync(syncMeter: true);
                    }
                    else if (engine.ActiveBranchCount == 0)
                    {
                        await StopTap("err.all_targets_lost", failed: true);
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
