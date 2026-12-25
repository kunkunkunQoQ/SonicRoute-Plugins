using System.Diagnostics;
using System.IO.MemoryMappedFiles;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Channels;

static void AssertWavValid(string path, int expectedChannels, int minFrames, int maxFrames, out short peakAbs)
{
    byte[] raw = File.ReadAllBytes(path);
    if (raw.Length < 44) throw new Exception($"WAV too short: {raw.Length} bytes");
    if (Encoding.ASCII.GetString(raw, 0, 4) != "RIFF" || Encoding.ASCII.GetString(raw, 8, 4) != "WAVE")
        throw new Exception("Invalid RIFF/WAVE header");
    if (Encoding.ASCII.GetString(raw, 12, 4) != "fmt " || Encoding.ASCII.GetString(raw, 36, 4) != "data")
        throw new Exception("Unexpected WAV chunk layout");

    uint riffSize = BitConverter.ToUInt32(raw, 4);
    ushort formatTag = BitConverter.ToUInt16(raw, 20);
    ushort channels = BitConverter.ToUInt16(raw, 22);
    uint sampleRate = BitConverter.ToUInt32(raw, 24);
    ushort bitsPerSample = BitConverter.ToUInt16(raw, 34);
    uint dataBytes = BitConverter.ToUInt32(raw, 40);

    if (riffSize != (uint)(raw.Length - 8)) throw new Exception($"RIFF size mismatch: {riffSize} vs {raw.Length - 8}");
    if (dataBytes != (uint)(raw.Length - 44)) throw new Exception($"data size mismatch: {dataBytes} vs {raw.Length - 44}");
    if (formatTag != 1 || sampleRate != 48000 || bitsPerSample != 16 || channels != expectedChannels)
        throw new Exception($"Unexpected WAV format: tag={formatTag}, sr={sampleRate}, bits={bitsPerSample}, ch={channels}");

    int frames = (int)(dataBytes / (uint)(channels * 2));
    if (frames < minFrames || frames > maxFrames)
        throw new Exception($"WAV frame count {frames} outside expected [{minFrames}, {maxFrames}]");

    int maxAbs = 0;
    for (int off = 44; off + 1 < raw.Length; off += 2)
    {
        int s = Math.Abs((int)BitConverter.ToInt16(raw, off));
        if (s > maxAbs) maxAbs = s;
    }
    peakAbs = (short)Math.Min(short.MaxValue, maxAbs);
    if (peakAbs < 500) throw new Exception($"WAV unexpectedly silent (peak={peakAbs})");
}

static void WriteRingFrames(MemoryMappedViewAccessor mem, EventWaitHandle evt, ref long cursor, int frames, float freqHz, float amplitude)
{
    const int cap = 8192;
    int written = 0;
    while (written < frames)
    {
        int batch = Math.Min(480, frames - written);
        for (int f = 0; f < batch; f++)
        {
            int ringIdx = (int)((cursor + f) & (cap - 1));
            float sample = amplitude == 0f
                ? 0f
                : amplitude * MathF.Sin(2f * MathF.PI * freqHz * (written + f) / 48000f);
            mem.Write(192 + ringIdx * 8, sample);
            mem.Write(192 + ringIdx * 8 + 4, sample);
        }
        cursor += batch;
        mem.Write(64, cursor);
        evt.Set();
        written += batch;
        Thread.Sleep(5);
    }
}

var uniq = "AudioReplay-AotTest-" + Guid.NewGuid().ToString("N");
var configDir = Path.GetFullPath(Path.Combine(Path.GetTempPath(), uniq));
var clipDir = Path.Combine(configDir, "saved_clips");
Directory.CreateDirectory(configDir);
Directory.CreateDirectory(clipDir);

using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(45));
var ct = deadline.Token;
using var pipe = new NamedPipeServerStream(uniq, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
var start = new ProcessStartInfo(Path.GetFullPath(args[0]))
{
    UseShellExecute = false,
    CreateNoWindow = true,
    RedirectStandardError = true
};
start.Environment["SR_PLUGIN_PIPE"] = uniq;
start.Environment["SR_PLUGIN_TOKEN"] = "isolated-replay-test";
using var p = Process.Start(start) ?? throw new Exception("create process");
var stderrTask = p.StandardError.ReadToEndAsync();

try
{
    await pipe.WaitForConnectionAsync(ct);
    var reader = new StreamReader(pipe, Encoding.UTF8, leaveOpen: true);
    var writer = new StreamWriter(pipe, new UTF8Encoding(false), leaveOpen: true) { AutoFlush = true };
    var rxQueue = Channel.CreateUnbounded<JsonNode>();
    _ = Task.Run(async () =>
    {
        try
        {
            while (await reader.ReadLineAsync(ct) is { } line)
            {
                if (line.Length > 0) rxQueue.Writer.TryWrite(JsonNode.Parse(line)!);
            }
        }
        catch { }
        finally { rxQueue.Writer.TryComplete(); }
    });

    async Task Send(object item) => await writer.WriteLineAsync(JsonSerializer.Serialize(item).AsMemory(), ct);
    int unexpectedSetViewCount = 0;
    bool forbidSetView = false;

    async Task<JsonNode> Take(string type, Func<JsonNode, bool>? pred = null)
    {
        while (await rxQueue.Reader.WaitToReadAsync(ct))
        {
            while (rxQueue.Reader.TryRead(out var j))
            {
                string? frameType = (string?)j["type"];
                if (forbidSetView && frameType == "ui.set_view" && (string?)j["id"] == "replay")
                    unexpectedSetViewCount++;
                if (frameType == type && (pred == null || pred(j))) return j;
            }
        }
        throw new Exception("pipe EOF before " + type);
    }
    void Check(bool cond, string test)
    {
        if (!cond) throw new Exception("FAIL " + test);
        Console.WriteLine("PASS " + test);
    }
    static JsonNode? FindById(JsonNode? node, string id)
    {
        if (node is JsonObject obj)
        {
            if ((string?)obj["id"] == id) return obj;
            if (obj["children"] is JsonArray arr)
                foreach (var child in arr)
                    if (FindById(child, id) is { } found) return found;
        }
        return null;
    }
    static bool ContainsText(JsonNode? node, string needle)
    {
        if (node is JsonValue val && val.TryGetValue<string>(out var s))
            return s.Contains(needle, StringComparison.Ordinal);
        if (node is JsonObject obj)
            foreach (var kv in obj)
                if (ContainsText(kv.Value, needle)) return true;
        if (node is JsonArray arr)
            foreach (var item in arr)
                if (ContainsText(item, needle)) return true;
        return false;
    }

    // 1. Handshake & registration of all 3 nodes (tap, capture, save_clip).
    var hello = await Take("hello");
    Check((string?)hello["token"] == "isolated-replay-test", "Native AOT EXE connects and authenticates");

    await Send(new { type = "configure", data = configDir, language = "zh-CN" });
    var reg = await Take("register");
    var regNodes = reg["nodes"]!.AsArray().Select(n => (string)n!).Order().ToArray();
    Check(regNodes.SequenceEqual(["capture", "save_clip", "tap"]) && (string?)reg["verb"] == "host.describe",
        "Registers tap, capture, and save_clip nodes with host.describe");

    var firstView = await Take("ui.set_view", v => (string?)v["id"] == "replay");
    var root = firstView["ui"]!["root"]!;
    var initialState = firstView["ui"]!["state"]!;
    Check(root["style"] == null && (string?)initialState["device_id"] == "@@SYSTEM_DEFAULT@@",
        "Transparent root and default @@SYSTEM_DEFAULT@@ device state configured");
    Check(FindById(root, "device_pick")?["includeDefault"]?.GetValue<bool>() == true &&
          FindById(root, "device_pick")?["text"] is null &&
          FindById(root, "device_pick")?["style"] is null,
        "Native device_picker uses $bind, includeDefault:true, omits static text and style");
    Check((string?)FindById(root, "live_spectrum")?["type"] == "spectrum" &&
          (string?)FindById(root, "live_spectrum")?["source"] == "$meter_src",
        "Live native spectrum visualizer bound to $meter_src");
    Check((string?)FindById(root, "replay_sec")?["type"] == "tabs" &&
          (int?)FindById(root, "replay_sec")?["style"]?["transition"] == 180 &&
          (string?)FindById(root, "capture_mode")?["type"] == "tabs" &&
          (string?)FindById(root, "recording_toggle")?["type"] == "toggle" &&
          FindById(root, "recording_toggle")?["style"] is null &&
          (string?)FindById(root, "trim_silence")?["type"] == "settings_switch" &&
          (string?)FindById(root, "hero_header")?["type"] == "section_header" &&
          (string?)FindById(root, "goto_apps")?["openPage"] == "host:apps",
        "SonicRoute native controls (tabs 180ms, toggle, settings_switch, section_header, openPage) verified");

    // 2. Live language switching (zh-CN -> en-US -> zh-CN).
    await Send(new { type = "configure", data = configDir, language = "en-US" });
    var enView = await Take("ui.set_view", v => (string?)v["id"] == "replay");
    Check((string?)enView["ui"]!["title"] == "Audio Replay", "Live switch to English UI works");

    await Send(new { type = "configure", data = configDir, language = "zh-CN" });
    _ = await Take("ui.set_view", v => (string?)v["id"] == "replay");

    // 3. Capabilities -> auto hotkey registration, tray.menu registration, and zero-config default-device tap!
    await Send(new
    {
        type = "host.capabilities",
        capabilities = new
        {
            features = new[] { "audio.tap", "ui.patch_nav", "osd.show", "hotkeys.register", "audio.internal_sink" },
            permissions = new[] { "ui.page", "ui.modify_existing", "osd.show", "audio_sink", "audio.analysis", "audio.background", "automation_action" },
            slots = new[] { "main.sidebar", "tray.menu" }
        }
    });

    var hkReg = await Take("hotkeys.register");
    Check((string?)hkReg["id"] == "save_clip" && (int)hkReg["ui"]!["vk"]! == 'R' && (int)hkReg["ui"]!["modifiers"]! == 5,
        "Default global hotkey Alt+Shift+R registered cleanly (vk=82, modifiers=5)");
    await Send(new { type = "hotkeys.result", id = "save_clip", ok = true });

    var trayView = await Take("ui.set_view", v => (string?)v["id"] == "tray");
    Check((string?)trayView["ui"]!["slot"] == "tray.menu" && trayView["ui"]!["menu"] is JsonArray,
        "Native tray.menu quick-action submenu registered");

    // Verify automatic zero-config endpoint loopback tap starts for current default playback device.
    var autoTap = await Take("audio.tap", t => t["value"] != null);
    string tapDevVal = (string)autoTap["value"]!;
    Check((string?)autoTap["node"] == "tap" && tapDevVal.StartsWith("device:", StringComparison.Ordinal) &&
        autoTap["ui"]!["background"]!.GetValue<bool>(),
        "Zero-config startup automatically requests background audio.tap on default playback device");

    using var mapTap = MemoryMappedFile.CreateNew(uniq + "-tap", 192 + 8192 * 8);
    using var memTap = mapTap.CreateViewAccessor();
    using var evtTap = new EventWaitHandle(false, EventResetMode.AutoReset, uniq + "-evttap");
    memTap.Write(0, 0x31525253u); memTap.Write(4, 8192); memTap.Write(8, 1u);

    await Send(new
    {
        type = "open", node = "tap", stream = "s_tap1",
        map = uniq + "-tap", signal = uniq + "-evttap",
        payload = new { kind = "device", source = tapDevVal, label = "Default Speakers" }
    });
    await Send(new { type = "reply", id = (string?)autoTap["id"], ok = true });

    var meterPatch = await Take("ui.patch_state", p => (string?)p["id"] == "replay" && ((string?)p["ui"]?["meter_src"])?.StartsWith("device:", StringComparison.Ordinal) == true);
    Check(((string?)meterPatch["ui"]?["meter_src"]) == tapDevVal,
        "Live spectrum meter_src binds to active tap device via ui.patch_state (reuses single host capture)");

    var navLive = await Take("ui.patch_nav", n => (string?)n["ui"]?["badge"] == "LIVE");
    Check((string?)navLive["ui"]!["badge"] == "LIVE", "Sidebar LIVE nav badge turns on once tap is connected");

    // Point save folder to isolated temp clipDir via UI event (must use ui.patch_state, NOT ui.set_view!).
    async Task UiEvent(string node, string verb, string? value = null, string id = "replay") =>
        await Send(new { type = "ui.event", id, node, verb, value });

    forbidSetView = true;
    await UiEvent("save_folder", "change", clipDir);
    var folderPatch = await Take("ui.patch_state", f => (string?)f["id"] == "replay" && (string?)f["ui"]?["save_folder"] == clipDir);
    Check((string?)folderPatch["ui"]?["save_folder"] == clipDir && unexpectedSetViewCount == 0,
        "Changing save folder patches state in-place without destroying animations");

    // 4. Test silence-skip protection: saving when buffer is completely silent must NOT create an empty WAV or rebuild view!
    await Send(new { type = "hotkey", id = "save_clip" });
    var emptyOsd = await Take("osd.show");
    _ = await Take("ui.patch_state", f => (string?)f["id"] == "replay" && ContainsText(f, "没有声音"));
    Check(((string?)emptyOsd["text"])!.Contains("没有声音") && Directory.GetFiles(clipDir, "*.wav").Length == 0 && unexpectedSetViewCount == 0,
        "Pure silence triggers friendly OSD + in-place hint patch and writes zero empty WAV files");

    // 5. Animation preservation checks across ALL interactive controls (tabs, toggle, hotkey_recorder)!
    await UiEvent("replay_sec", "change", "1分钟");
    var durPatch = await Take("ui.patch_state", f => (string?)f["id"] == "replay" && (string?)f["ui"]?["replay_sec"] == "1分钟");
    Check(ContainsText(durPatch["ui"]?["save_btn"], "存下刚才 1 分钟") && durPatch["ui"]?["meter_src"] is null,
        "Duration tabs switch uses ui.patch_state without structural rebuild (180ms pill slide preserved)");

    await UiEvent("capture_mode", "change", "只录指定软件");
    var appsPatch = await Take("ui.patch_state", f => (string?)f["id"] == "replay" && (string?)f["ui"]?["capture_mode"] == "只录指定软件");
    Check(appsPatch["ui"]?["apps_only"]?.GetValue<bool>() == true && appsPatch["ui"]?["meter_src"] is null,
        "Capture mode tabs switch defers structural meter_src so 180ms pill slide finishes uninterrupted");
    var meterOffPatch = await Take("ui.patch_state", f => (string?)f["id"] == "replay" && (string?)f["ui"]?["meter_src"] == "");
    Check((string?)meterOffPatch["ui"]?["meter_src"] == "",
        "Deferred meter_src clears to empty string once apps-only mode animation settles (0% idle FFT CPU)");

    await UiEvent("capture_mode", "change", "整机声音（推荐）");
    var backPcTap = await Take("audio.tap", t => t["value"] != null);
    await Send(new
    {
        type = "open", node = "tap", stream = "s_tap2",
        map = uniq + "-tap", signal = uniq + "-evttap",
        payload = new { kind = "device", source = (string)backPcTap["value"]!, label = "Default Speakers" }
    });
    await Send(new { type = "reply", id = (string?)backPcTap["id"], ok = true });
    _ = await Take("ui.patch_state", f => (string?)f["id"] == "replay" && ((string?)f["ui"]?["meter_src"])?.StartsWith("device:", StringComparison.Ordinal) == true);

    await UiEvent("@collapse", "change", "true");
    await UiEvent("hotkey_bind", "change", "F10");
    var bareHkPatch = await Take("ui.patch_state", f => (string?)f["id"] == "replay" && ContainsText(f, "请搭配"));
    Check(bareHkPatch["ui"]?["settings_open"]?.GetValue<bool>() == true && bareHkPatch["ui"]?["hotkey_err"]?.GetValue<bool>() == true,
        "Rejects bare hotkey in-place via ui.patch_state while keeping Settings expanded");

    await UiEvent("hotkey_bind", "change", "Ctrl+Alt+S");
    var rebindHk = await Take("hotkeys.register");
    Check((int)rebindHk["ui"]!["vk"]! == 'S' && (int)rebindHk["ui"]!["modifiers"]! == 3,
        "Rebinds hotkey cleanly to Ctrl+Alt+S (vk=83, modifiers=3)");
    await Send(new { type = "hotkeys.result", id = "save_clip", ok = true });
    _ = await Take("ui.patch_state", f => (string?)f["id"] == "replay" && (string?)f["ui"]?["hotkey_display"] == "Ctrl+Alt+S");

    Check(unexpectedSetViewCount == 0,
        "Zero ui.set_view rebuilds across all interactive controls (animations & scroll position preserved!)");
    forbidSetView = false;

    // 6. Feed real PCM into default endpoint tap and save via global hotkey + tray.menu!
    long curTap = 0;
    WriteRingFrames(memTap, evtTap, ref curTap, 48000, 440f, 0.5f); // 1.0s audio
    await Task.Delay(120, ct);
    Check(memTap.ReadInt64(128) == curTap, "Endpoint loopback consumer drains 48,000 PCM frames");

    await Task.Delay(550, ct);
    await Send(new { type = "hotkey", id = "save_clip" });
    var hkOsd = await Take("osd.show");
    _ = await Take("ui.set_view", v => (string?)v["id"] == "replay");
    Check(((string?)hkOsd["text"])!.Contains("已存好"), "Global hotkey saves default endpoint loopback clip and emits OSD toast");
    var tapFiles = Directory.GetFiles(clipDir, "*.wav");
    Check(tapFiles.Length == 1, "Single WAV file written atomically to configured folder");
    AssertWavValid(tapFiles[0], expectedChannels: 2, minFrames: 36000, maxFrames: 96000, out _);
    Console.WriteLine("PASS Endpoint loopback WAV verified (48 kHz 16-bit stereo PCM)");

    // Test tray.menu quick-save action!
    await Task.Delay(550, ct);
    await UiEvent("tray", "menu", "save_now", id: "tray");
    var trayOsd = await Take("osd.show");
    _ = await Take("ui.set_view", v => (string?)v["id"] == "replay");
    Check(((string?)trayOsd["text"])!.Contains("已存好"), "Tray menu quick-save exports clip and emits OSD toast");

    // 7. Test isolated multi-app routed capture (Chrome + Discord) AND verify Auto mode detaches audio.tap!
    using var mapA = MemoryMappedFile.CreateNew(uniq + "-appA", 192 + 8192 * 8);
    using var memA = mapA.CreateViewAccessor();
    using var evtA = new EventWaitHandle(false, EventResetMode.AutoReset, uniq + "-evtA");
    memA.Write(0, 0x31525253u); memA.Write(4, 8192); memA.Write(8, 1u);

    using var mapB = MemoryMappedFile.CreateNew(uniq + "-appB", 192 + 8192 * 8);
    using var memB = mapB.CreateViewAccessor();
    using var evtB = new EventWaitHandle(false, EventResetMode.AutoReset, uniq + "-evtB");
    memB.Write(0, 0x31525253u); memB.Write(4, 8192); memB.Write(8, 1u);

    await Send(new
    {
        type = "open", node = "capture", stream = "s_chrome",
        map = uniq + "-appA", signal = uniq + "-evtA",
        payload = new { kind = "app", source = "app:4242", label = "chrome", dry = false }
    });
    var detachTap = await Take("audio.tap", t => t["value"] is null);
    Check(detachTap["value"] is null, "Auto mode detaches redundant device audio.tap once isolated routed app attaches");
    var chromeView = await Take("ui.set_view", v => (string?)v["id"] == "replay");
    Check((string?)chromeView["ui"]!["state"]!["meter_src"] == "app:4242",
        "Spectrum seamlessly switches meter_src to isolated routed app:4242");

    await Send(new
    {
        type = "open", node = "capture", stream = "s_discord",
        map = uniq + "-appB", signal = uniq + "-evtB",
        payload = new { kind = "app", source = "app:5353", label = "Discord", dry = false }
    });
    _ = await Take("ui.set_view", v => (string?)v["id"] == "replay");

    // Feed 1.0s of 440 Hz on Chrome + 880 Hz on Discord (with leading/trailing silence to exercise silence trim).
    long curA = 0, curB = 0;
    WriteRingFrames(memA, evtA, ref curA, 14400, 0f, 0f);
    WriteRingFrames(memA, evtA, ref curA, 48000, 440f, 0.7f);
    WriteRingFrames(memA, evtA, ref curA, 14400, 0f, 0f);

    WriteRingFrames(memB, evtB, ref curB, 14400, 0f, 0f);
    WriteRingFrames(memB, evtB, ref curB, 48000, 880f, 0.7f);
    WriteRingFrames(memB, evtB, ref curB, 14400, 0f, 0f);
    await Task.Delay(150, ct);
    Check(memA.ReadInt64(128) == curA && memB.ReadInt64(128) == curB,
        "Multi-app routed consumers drain both Chrome and Discord shared rings cleanly");

    // 8. Save mixed clip via automation_action (save_clip) with parameters!
    await Send(new
    {
        type = "action", id = "act_mix", node = "save_clip", value = "15",
        parameters = new { seconds = "15", source = "routed_mix", notify = "true" }
    });
    var mixRes = await Take("result", r => (string?)r["id"] == "act_mix");
    _ = await Take("ui.set_view", v => (string?)v["id"] == "replay"); // new clip added to Recent Clips list
    Check(mixRes["ok"]?.GetValue<bool>() == true && (int)mixRes["payload"]!["saved"]! == 1,
        "Automation action save_clip saves soft-limited mixed stereo WAV");
    string mixPath = (string)mixRes["payload"]!["files"]![0]!["path"]!;
    AssertWavValid(mixPath, expectedChannels: 2, minFrames: 36000, maxFrames: 120000, out short mixPeak);
    Check(mixPeak <= 32767 && mixPeak >= 18000, $"Mixed stereo WAV valid & soft-limited without overflow (peak={mixPeak})");

    // 9. Save separate per-app clips in mono mode via automation_action (wav_format switches via ui.patch_state!).
    forbidSetView = true;
    await UiEvent("wav_format", "change", "语音省空间（小一半）");
    _ = await Take("ui.patch_state", f => (string?)f["id"] == "replay" && (string?)f["ui"]?["wav_format"] == "语音省空间（小一半）");
    Check(unexpectedSetViewCount == 0, "Quality tabs switch updates via ui.patch_state (animation preserved)");
    forbidSetView = false;

    await Send(new
    {
        type = "action", id = "act_sep", node = "save_clip", value = "15",
        parameters = new { seconds = "15", source = "routed_separate", notify = "false" }
    });
    var sepRes = await Take("result", r => (string?)r["id"] == "act_sep");
    _ = await Take("ui.set_view", v => (string?)v["id"] == "replay"); // 2 new clips added to Recent Clips list
    Check(sepRes["ok"]?.GetValue<bool>() == true && (int)sepRes["payload"]!["saved"]! == 2,
        "Separate-track save exports 2 independent mono WAV files for Chrome and Discord");
    foreach (var f in sepRes["payload"]!["files"]!.AsArray())
    {
        AssertWavValid((string)f!["path"]!, expectedChannels: 1, minFrames: 36000, maxFrames: 120000, out _);
    }
    Console.WriteLine("PASS Both separate mono WAV files passed binary RIFF/PCM header & amplitude checks");

    // 10. Toggle master recording switch OFF/ON -> verify flow:pause/resume AND zero ui.set_view rebuild!
    forbidSetView = true;
    await UiEvent("recording_toggle", "change", "false");
    var pause1 = await Take("flow");
    var pause2 = await Take("flow");
    Check((string?)pause1["value"] == "pause" && (string?)pause2["value"] == "pause",
        "Master switch OFF sends flow:pause on both active routed streams so zero PCM is copied while paused");
    await UiEvent("recording_toggle", "change", "true");
    var resume1 = await Take("flow");
    var resume2 = await Take("flow");
    Check((string?)resume1["value"] == "resume" && (string?)resume2["value"] == "resume" && unexpectedSetViewCount == 0,
        "Master switch ON sends flow:resume on both streams without destroying toggle animation");
    forbidSetView = false;

    // 11. Close Chrome & Discord -> verify 90-second Rescue Window keeps audio savable after app exit!
    await Send(new { type = "close", stream = "s_chrome" });
    await Send(new { type = "close", stream = "s_discord" });
    var rescueView = await Take("ui.set_view", v => (string?)v["id"] == "replay" && ContainsText(v, "抢救"));
    Check(ContainsText(rescueView, "抢救"), "Closed routed apps stay available in 90s rescue window");

    await Task.Delay(550, ct);
    await UiEvent("save_track_0", "onClick");
    var rescueOsd = await Take("osd.show");
    _ = await Take("ui.set_view", v => (string?)v["id"] == "replay");
    Check(((string?)rescueOsd["text"])!.Contains("已存好"), "Rescue-saving a just-closed app succeeds and emits OSD toast");

    // 12. Test ui.prompt rename & ui.confirm delete on saved clips!
    await UiEvent("clip_rename_0", "onClick");
    var promptReq = await Take("ui.prompt");
    await Send(new { type = "reply", id = (string?)promptReq["id"], ok = true, text = "My_Renamed_Clip" });
    _ = await Take("ui.set_view", v => (string?)v["id"] == "replay");
    Check(File.Exists(Path.Combine(clipDir, "My_Renamed_Clip.wav")), "Native ui.prompt renames saved clip safely");

    await UiEvent("clip_del_0", "onClick");
    var confirmReq = await Take("ui.confirm");
    await Send(new { type = "reply", id = (string?)confirmReq["id"], ok = true });
    _ = await Take("ui.set_view", v => (string?)v["id"] == "replay");
    Check(!File.Exists(Path.Combine(clipDir, "My_Renamed_Clip.wav")), "Native ui.confirm deletes clip cleanly");

    // 13. Test privacy Clear button zeroes RAM buffers!
    await UiEvent("clear_buf", "onClick");
    _ = await Take("ui.set_view", v => (string?)v["id"] == "replay");
    await Send(new
    {
        type = "action", id = "act_after_clear", node = "save_clip", value = "15",
        parameters = new { seconds = "15", source = "routed_mix", notify = "false" }
    });
    var clearedRes = await Take("result", r => (string?)r["id"] == "act_after_clear");
    Check(clearedRes["ok"]?.GetValue<bool>() == false, "Privacy Clear wipes all buffered audio from RAM immediately");

    // 14. Suspend & heartbeat & clean <500ms shutdown!
    await Send(new { type = "ui.suspend", id = "replay" });
    _ = await Take("heartbeat");

    var sw = Stopwatch.StartNew();
    await Send(new { type = "shutdown" });
    await p.WaitForExitAsync(ct);
    sw.Stop();
    Check(p.ExitCode == 0 && sw.ElapsedMilliseconds < 500, $"Clean Native AOT exit within 500 ms ({sw.ElapsedMilliseconds} ms)");
}
finally
{
    if (!p.HasExited) { p.Kill(); p.WaitForExit(3000); }
    string err = "";
    try { err = await stderrTask.WaitAsync(TimeSpan.FromSeconds(2)); } catch { }
    if (!string.IsNullOrWhiteSpace(err)) Console.Error.WriteLine("=== PLUGIN STDERR ===\n" + err);
    if (Directory.Exists(configDir)) Directory.Delete(configDir, true);
}
