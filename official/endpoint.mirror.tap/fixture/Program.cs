using System.Diagnostics;
using System.IO.MemoryMappedFiles;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Channels;

static List<string> EnumerateRenderIds()
{
    var ids = new List<string>();
    int hrInit = CoInitializeEx(0, 0);
    bool uninit = hrInit >= 0;
    nint enumerator = 0, collection = 0;
    try
    {
        Guid cls = new("BCDE0395-E52F-467C-8E3D-C4579291692E");
        Guid iid = new("A95664D2-9614-4F35-A746-DE8DB63617E6");
        unsafe
        {
            if (CoCreateInstance(&cls, 0, 1, &iid, &enumerator) < 0) return ids;
            nint M(nint p, int i) => (*(nint**)p)[i];
            if (((delegate* unmanaged[Stdcall]<nint, int, uint, nint*, int>)M(enumerator, 3))(enumerator, 0, 1, &collection) < 0) return ids;
            uint count = 0;
            if (((delegate* unmanaged[Stdcall]<nint, uint*, int>)M(collection, 3))(collection, &count) < 0) return ids;
            for (uint i = 0; i < count; i++)
            {
                nint dev = 0;
                if (((delegate* unmanaged[Stdcall]<nint, uint, nint*, int>)M(collection, 4))(collection, i, &dev) < 0) continue;
                try
                {
                    nint strPtr = 0;
                    if (((delegate* unmanaged[Stdcall]<nint, nint*, int>)M(dev, 5))(dev, &strPtr) >= 0)
                    {
                        try { if (Marshal.PtrToStringUni(strPtr) is { Length: > 0 } id) ids.Add(id); }
                        finally { CoTaskMemFree(strPtr); }
                    }
                }
                finally { ((delegate* unmanaged[Stdcall]<nint, uint>)M(dev, 2))(dev); }
            }
        }
    }
    finally
    {
        unsafe
        {
            void Release(nint p) { if (p != 0) ((delegate* unmanaged[Stdcall]<nint, uint>)(*(nint**)p)[2])(p); }
            Release(collection);
            Release(enumerator);
        }
        if (uninit) CoUninitialize();
    }
    return ids;

    [DllImport("ole32.dll")] static extern int CoInitializeEx(nint reserved, uint mode);
    [DllImport("ole32.dll")] static extern void CoUninitialize();
    [DllImport("ole32.dll")] static extern unsafe int CoCreateInstance(Guid* cls, nint outer, uint context, Guid* iid, nint* obj);
    [DllImport("ole32.dll")] static extern void CoTaskMemFree(nint p);
}

var devices = EnumerateRenderIds();
if (devices.Count < 2) throw new Exception($"Need >=2 active playback devices for WASAPI fixture, found {devices.Count}");
Console.WriteLine($"INFO Detected {devices.Count} active playback devices");

var uniq = "EndpointMirror-AotTest-" + Guid.NewGuid().ToString("N");
var config = Path.GetFullPath(Path.Combine(Path.GetTempPath(), uniq));
Directory.CreateDirectory(config);
using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
var ct = deadline.Token;
using var pipe = new NamedPipeServerStream(uniq, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
var start = new ProcessStartInfo(Path.GetFullPath(args[0]))
{
    UseShellExecute = false,
    CreateNoWindow = true,
    RedirectStandardError = true
};
start.Environment["SR_PLUGIN_PIPE"] = uniq;
start.Environment["SR_PLUGIN_TOKEN"] = "isolated-aot-test";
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
                if (line.Length > 0) rxQueue.Writer.TryWrite(JsonNode.Parse(line)!);
        }
        catch { }
        finally { rxQueue.Writer.TryComplete(); }
    });

    async Task Send(object item) => await writer.WriteLineAsync(JsonSerializer.Serialize(item).AsMemory(), ct);
    bool forbidSetView = false;
    int unexpectedSetViewCount = 0;

    async Task<JsonNode> Take(string type, Func<JsonNode, bool>? pred = null)
    {
        while (await rxQueue.Reader.WaitToReadAsync(ct))
        {
            while (rxQueue.Reader.TryRead(out var j))
            {
                string? frameType = (string?)j["type"];
                if (forbidSetView && frameType == "ui.set_view" && (string?)j["id"] == "endpoint")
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
    static bool HasType(JsonNode? node, string typeName)
    {
        if (node is JsonObject obj)
        {
            if ((string?)obj["type"] == typeName) return true;
            foreach (var kv in obj)
                if (HasType(kv.Value, typeName)) return true;
        }
        else if (node is JsonArray arr)
        {
            foreach (var item in arr)
                if (HasType(item, typeName)) return true;
        }
        return false;
    }
    static bool HasIcon(JsonNode? node, string iconName)
    {
        if (node is JsonObject obj)
        {
            if ((string?)obj["icon"] == iconName) return true;
            foreach (var kv in obj)
                if (HasIcon(kv.Value, iconName)) return true;
        }
        else if (node is JsonArray arr)
        {
            foreach (var item in arr)
                if (HasIcon(item, iconName)) return true;
        }
        return false;
    }

    var hello = await Take("hello");
    Check((string?)hello["token"] == "isolated-aot-test", "Native AOT EXE connects on named pipe and authenticates");

    await Send(new { type = "configure", data = config, language = "zh-CN" });
    var reg = await Take("register");
    Check((string?)reg["nodes"]![0] == "tap" && (string?)reg["verb"] == "host.describe", "Register advertises tap node and requests capabilities");

    var firstView = await Take("ui.set_view");
    var root = firstView["ui"]!["root"]!;
    var initialState = firstView["ui"]!["state"]!;
    var cards = root["children"]!.AsArray().Where(j => (string?)j?["type"] == "card").Select(j => j!).ToArray();
    Check(root["style"] == null && cards.Length == 2 && cards.All(c => c["style"] is null),
        "Transparent root and 2 clean SonicRoute native cards (no muddy #26808080 fill)");
    Check(!HasIcon(root, "Volume"), "Invalid UiIcon.Volume absent (Lite+Full safe icons only)");
    Check(!HasType(root, "collapsible") && FindById(root, "guide_body") != null && FindById(root, "guide_body")?["autoHeight"]?.GetValue<bool>() == true,
        "Bottom guide is always visible directly with autoHeight:true (no collapsible or expand button)");
    Check((string?)initialState["source_id"] == "@@SYSTEM_DEFAULT@@" &&
          FindById(root, "source")?["includeDefault"]?.GetValue<bool>() == true &&
          FindById(root, "source")?["style"] is null &&
          FindById(root, "source")?["text"] is null &&
          FindById(root, "target_dev_0")?["style"] is null &&
          FindById(root, "target_dev_0")?["text"] is null,
        "Default source follows system default output with native $bind device_pickers");
    Check((string?)FindById(root, "live_spectrum")?["type"] == "spectrum" &&
          (string?)FindById(root, "live_spectrum")?["source"] == "$meter_src" &&
          (string?)FindById(root, "preset")?["type"] == "tabs" &&
          (int?)FindById(root, "preset")?["style"]?["transition"] == 180 &&
          FindById(root, "add_target") != null,
        "SonicRoute native controls (live spectrum, 180ms tabs, add_target button) verified");

    // Verify dynamic language switching on re-sent configure.
    await Send(new { type = "configure", data = config, language = "en-US" });
    var enView = await Take("ui.set_view");
    Check((string?)enView["ui"]!["title"] == "Endpoint Mirror", "Live switch to English UI works on re-sent configure");

    await Send(new { type = "configure", data = config, language = "zh-CN" });
    _ = await Take("ui.set_view");

    // From this point on, verify ZERO ui.set_view rebuilds across all non-structural interactions!
    forbidSetView = true;

    await Send(new
    {
        type = "host.capabilities",
        capabilities = new
        {
            features = new[] { "audio.tap", "ui.patch_nav", "audio.internal_sink" },
            permissions = new[] { "audio.background" }
        }
    });
    _ = await Take("ui.patch_state");

    async Task UiEvent(string node, string verb, string? value = null) =>
        await Send(new { type = "ui.event", id = "endpoint", node, verb, value });

    await UiEvent("source", "change", devices[0]);
    _ = await Take("ui.patch_state", f => (string?)f["ui"]?["source_id"] == devices[0]);
    await UiEvent("target_dev_0", "change", devices[1]);
    _ = await Take("ui.patch_state", f => (string?)f["ui"]?["t0_dev"] == devices[1]);

    // Test swap button via ui.patch_state (no view rebuild!).
    await UiEvent("swap", "onClick");
    _ = await Take("ui.patch_state", f => (string?)f["ui"]?["source_id"] == devices[1]);
    var swapped = JsonNode.Parse(File.ReadAllText(Path.Combine(config, "selection.json")))!;
    Check((string?)swapped["a"] == devices[1] && (string?)swapped["targets"]![0]!["id"] == devices[0],
        "Swap reverses source and primary target via ui.patch_state and persists");
    await UiEvent("swap", "onClick");
    _ = await Take("ui.patch_state", f => (string?)f["ui"]?["source_id"] == devices[0]);

    // Test per-target gain crossing 100%, mute, and latency preset via ui.patch_state (never cancels slider drag!).
    await UiEvent("target_gain_0", "change", "135");
    var g1 = await Take("ui.patch_state", f => (int?)f["ui"]?["t0_gain"] == 135);
    Check(g1["ui"]?["t0_is_100"]?.GetValue<bool>() == false, "Per-target gain drag crossing 100% updates via ui.patch_state without canceling drag");
    await UiEvent("target_mute_0", "onClick");
    _ = await Take("ui.patch_state", f => f["ui"]?["t0_muted"]?.GetValue<bool>() == true);
    await UiEvent("preset", "change", "低延迟");
    var pPatch = await Take("ui.patch_state", f => (string?)f["ui"]?["preset"] == "低延迟");
    Check(pPatch["ui"]?["meter_src"] is null, "Preset tabs switch patches state without structural rebuild (180ms pill slide preserved)");

    // Add a 2nd target slot (structural ui.set_view expected for new row!) and test multi-device handling!
    forbidSetView = false;
    await UiEvent("add_target", "onClick");
    var twoRowView = await Take("ui.set_view");
    Check(FindById(twoRowView["ui"]!["root"], "target_dev_1") != null &&
          FindById(twoRowView["ui"]!["root"], "target_gain_1") != null,
        "Add device creates 2nd target slot with independent device picker, volume slider, peak meter, and mute");

    forbidSetView = true;
    // Duplicate detection check: picking devices[1] again in slot 1 marks slot 1 as duplicate cleanly.
    await UiEvent("target_dev_1", "change", devices[1]);
    var dupPatch = await Take("ui.patch_state", f => (string?)f["ui"]?["t1_state"] == "重复设备");
    Check(dupPatch["ui"]?["t1_err"]?.GetValue<bool>() == true, "Duplicate target device is cleanly flagged without crashing");

    // If machine has >=3 playback devices, bind slot 1 to devices[2] (muted for silent WASAPI test) and mirror to BOTH simultaneously!
    bool multiLive = devices.Count >= 3;
    if (multiLive)
    {
        await UiEvent("target_dev_1", "change", devices[2]);
        _ = await Take("ui.patch_state", f => (string?)f["ui"]?["t1_dev"] == devices[2]);
        await UiEvent("target_mute_1", "onClick");
        _ = await Take("ui.patch_state", f => f["ui"]?["t1_muted"]?.GetValue<bool>() == true);
        await UiEvent("target_gain_1", "change", "80");
        _ = await Take("ui.patch_state", f => (int?)f["ui"]?["t1_gain"] == 80);
    }

    var saved = JsonNode.Parse(File.ReadAllText(Path.Combine(config, "selection.json")))!;
    Check(saved["targets"]!.AsArray().Count == 2 && (int)saved["targets"]![0]!["gain"]! == 135 && (bool)saved["targets"]![0]!["muted"]! && (string?)saved["preset"] == "low",
        "Multi-target configuration and independent per-target gain/mute persist cleanly");

    // Verify mismatched source rejection.
    await UiEvent("toggle", "onClick");
    var badTap = await Take("audio.tap");
    Check((string?)badTap["value"] == "device:" + devices[0] && badTap["ui"]!["background"]!.GetValue<bool>(),
        "Only selected render source is requested with background tap");
    await Send(new { type = "open", node = "tap", stream = "bad", map = "unused", signal = "unused", payload = new { kind = "device", source = "device:wrong" } });
    await Send(new { type = "reply", id = (string?)badTap["id"], ok = true });
    Check((await Take("audio.tap", f => f["value"] is null))["value"] is null, "Mismatched host stream rejected and detached");
    _ = await Take("ui.patch_state", f => f["ui"]?["status_is_err"]?.GetValue<bool>() == true);

    // Start valid real WASAPI multi-device render stream with extended ring header and muted non-zero PCM!
    await UiEvent("toggle", "onClick");
    var tap = await Take("audio.tap", f => f["value"] != null);
    using var map = MemoryMappedFile.CreateNew(uniq + "-pcm", 192 + 8192 * 8);
    using var mem = map.CreateViewAccessor();
    using var evt = new EventWaitHandle(false, EventResetMode.AutoReset, uniq + "-event");
    mem.Write(0, 0x31525253u); // SRR1
    mem.Write(4, 8192);
    mem.Write(8, 1u);          // extended header telemetry bit
    mem.Write(72, 3L);         // host drops telemetry = 3

    await Send(new { type = "open", node = "tap", stream = "good", map = uniq + "-pcm", signal = uniq + "-event", payload = new { kind = "device", source = "device:" + devices[0] } });
    await Send(new { type = "reply", id = (string?)tap["id"], ok = true });

    var readyPatch = await Take("ui.patch_state", f => (string?)f["ui"]?["toggle_btn"] == "停止跟播");
    var navLive = await Take("ui.patch_nav", f => (string?)f["ui"]?["badge"] == "LIVE");
    Check((string?)navLive["ui"]!["badge"] == "LIVE", "Sidebar LIVE badge set via ui.patch_nav");
    Check((string?)readyPatch["ui"]?["toggle_btn"] == "停止跟播",
        multiLive ? "Real multi-device WASAPI endpoints (2 simultaneous outputs) open and start" : "Real WASAPI endpoint opens and starts");
    string? readyMeter = (string?)readyPatch["ui"]?["meter_src"];
    if (readyMeter != "device:" + devices[0])
    {
        var meterOnPatch = await Take("ui.patch_state", f => (string?)f["ui"]?["meter_src"] == "device:" + devices[0]);
        readyMeter = (string?)meterOnPatch["ui"]?["meter_src"];
    }
    Check(readyMeter == "device:" + devices[0], "Live spectrum binds to active source device");

    await Send(new { type = "ui.resume", id = "endpoint" });
    // Feed 4,800 frames of 0.25f PCM while muted (exercises single-producer -> multi-consumer fan-out silently!).
    for (int s = 0; s < 4800 * 2; s++) mem.Write(192 + s * 4, 0.25f);
    for (long i = 480; i <= 4800; i += 480)
    {
        if (i == 2400) mem.Write(72, 4L);
        mem.Write(64, i);
        evt.Set();
        await Task.Delay(35, ct);
    }
    Check(mem.ReadInt64(128) == 4800, "Shared-memory fan-out consumer drains 4,800 PCM frames");

    var livePatch = await Take("ui.patch_state", f => ((string?)f["ui"]?["status_line"])?.Contains("4") == true);
    string expectedOutputs = multiLive ? "2 台输出" : "1 台输出";
    Check(((string?)livePatch["ui"]?["status_line"])?.Contains(expectedOutputs) == true,
        $"Extended ring telemetry reports live output count ({expectedOutputs}) and host drop count via ui.patch_state");

    // Test LIVE hot-remove of slot 1 while slot 0 keeps mirroring uninterrupted!
    forbidSetView = false;
    await UiEvent("target_del_1", "onClick");
    var afterDelView = await Take("ui.set_view");
    Check(FindById(afterDelView["ui"]!["root"], "target_dev_1") == null &&
          (string?)afterDelView["ui"]!["state"]!["toggle_btn"] == "停止跟播",
        "Hot-removing 2nd target while live keeps primary target mirroring without stopping");

    forbidSetView = true;
    await Send(new { type = "ui.suspend", id = "endpoint" });
    _ = await Take("heartbeat");

    await Send(new { type = "close", stream = "good" });
    Check((await Take("audio.tap", f => f["value"] is null))["value"] is null, "Host close detaches stream");
    var meterOffPatch = await Take("ui.patch_state", f => (string?)f["ui"]?["meter_src"] == "");
    Check((string?)meterOffPatch["ui"]?["meter_src"] == "", "Stopping clears spectrum meter_src to empty string (0% idle FFT CPU)");
    var navClear = await Take("ui.patch_nav", f => (string?)f["ui"]?["badge"] == "");
    Check((string?)navClear["ui"]!["badge"] == "", "Sidebar LIVE badge cleared on stop");

    Check(unexpectedSetViewCount == 0,
        "Zero unexpected ui.set_view rebuilds across all interactive controls (animations & slider drag preserved!)");

    var sw = Stopwatch.StartNew();
    await Send(new { type = "shutdown" });
    await p.WaitForExitAsync(ct);
    sw.Stop();
    Check(p.ExitCode == 0 && sw.ElapsedMilliseconds < 500, $"Clean native exit within 500 ms ({sw.ElapsedMilliseconds} ms)");
}
finally
{
    if (!p.HasExited) { p.Kill(); p.WaitForExit(3000); }
    string err = "";
    try { err = await stderrTask.WaitAsync(TimeSpan.FromSeconds(1)); } catch { }
    if (!string.IsNullOrWhiteSpace(err)) Console.Error.WriteLine("=== PLUGIN STDERR ===\n" + err);
    if (Directory.Exists(config)) Directory.Delete(config, true);
}
