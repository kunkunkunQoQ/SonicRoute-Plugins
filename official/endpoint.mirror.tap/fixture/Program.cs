using System.Diagnostics;
using System.IO.MemoryMappedFiles;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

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

var uniq = "EndpointMirror-AotTest-" + Guid.NewGuid().ToString("N");
var config = Path.GetFullPath(Path.Combine(Path.GetTempPath(), uniq));
Directory.CreateDirectory(config);
using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
var ct = deadline.Token;
using var pipe = new NamedPipeServerStream(uniq, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
var start = new ProcessStartInfo(Path.GetFullPath(args[0])) { UseShellExecute = false, CreateNoWindow = true };
start.Environment["SR_PLUGIN_PIPE"] = uniq;
start.Environment["SR_PLUGIN_TOKEN"] = "isolated-aot-test";
using var p = Process.Start(start) ?? throw new Exception("create process");

try
{
    await pipe.WaitForConnectionAsync(ct);
    using var reader = new StreamReader(pipe, Encoding.UTF8, leaveOpen: true);
    using var writer = new StreamWriter(pipe, new UTF8Encoding(false), leaveOpen: true) { AutoFlush = true };

    async Task Send(object item) => await writer.WriteLineAsync(JsonSerializer.Serialize(item).AsMemory(), ct);
    async Task<JsonNode> Take(string type)
    {
        while (await reader.ReadLineAsync(ct) is { } s)
        {
            var j = JsonNode.Parse(s)!;
            if ((string?)j["type"] == type) return j;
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

    var hello = await Take("hello");
    Check((string?)hello["token"] == "isolated-aot-test", "Native AOT EXE connects on named pipe and authenticates");

    await Send(new { type = "configure", data = config, language = "zh-CN" });
    var reg = await Take("register");
    Check((string?)reg["nodes"]![0] == "tap" && (string?)reg["verb"] == "host.describe", "Register advertises tap node and requests capabilities");

    var firstView = await Take("ui.set_view");
    var root = firstView["ui"]!["root"]!;
    var cards = root["children"]!.AsArray().Where(j => (string?)j?["type"] == "card").Select(j => j!).ToArray();
    Check(root["style"] == null && cards.Length == 3 && cards.All(c => (string?)c["style"]?["background"] == "#26808080"),
        "Transparent root and translucent cards retained");
    Check((string?)FindById(root, "source")?["type"] == "device_picker" && (string?)FindById(root, "source")?["flow"] == "render",
        "Native render device_picker used for source and target");

    // Verify dynamic language switching on re-sent configure.
    await Send(new { type = "configure", data = config, language = "en-US" });
    var enView = await Take("ui.set_view");
    Check((string?)enView["ui"]!["title"] == "Endpoint Mirror", "Live switch to English UI works on re-sent configure");

    await Send(new { type = "configure", data = config, language = "zh-CN" });
    _ = await Take("ui.set_view");

    await Send(new
    {
        type = "host.capabilities",
        capabilities = new
        {
            features = new[] { "audio.tap", "ui.patch_nav", "audio.internal_sink" },
            permissions = new[] { "audio.background" }
        }
    });
    _ = await Take("ui.set_view");

    async Task UiEvent(string node, string verb, string? value = null) =>
        await Send(new { type = "ui.event", id = "endpoint", node, verb, value });

    await UiEvent("source", "change", devices[0]); _ = await Take("ui.set_view");
    await UiEvent("destination", "change", devices[1]); _ = await Take("ui.set_view");

    // Test swap button.
    await UiEvent("swap", "onClick"); _ = await Take("ui.set_view");
    var swapped = JsonNode.Parse(File.ReadAllText(Path.Combine(config, "selection.json")))!;
    Check((string?)swapped["a"] == devices[1] && (string?)swapped["b"] == devices[0], "Swap reverses source and destination and persists");
    await UiEvent("swap", "onClick"); _ = await Take("ui.set_view");

    // Test gain, mute, and latency preset persistence (keep muted=true so real WASAPI outputs pure silence during test!).
    await UiEvent("gain", "change", "135"); _ = await Take("ui.set_view");
    await UiEvent("mute", "onClick"); _ = await Take("ui.set_view");
    await UiEvent("preset", "change", "低延迟"); _ = await Take("ui.set_view");
    var saved = JsonNode.Parse(File.ReadAllText(Path.Combine(config, "selection.json")))!;
    Check((int)saved["gain"]! == 135 && (bool)saved["muted"]! && (string?)saved["preset"] == "low",
        "Gain, mute, and low-latency preset persist cleanly");

    // Verify mismatched source rejection.
    await UiEvent("toggle", "onClick");
    var badTap = await Take("audio.tap"); _ = await Take("ui.set_view");
    Check((string?)badTap["value"] == "device:" + devices[0] && badTap["ui"]!["background"]!.GetValue<bool>(),
        "Only selected render source is requested with background tap");
    await Send(new { type = "open", node = "tap", stream = "bad", map = "unused", signal = "unused", payload = new { kind = "device", source = "device:wrong" } });
    await Send(new { type = "reply", id = (string?)badTap["id"], ok = true });
    Check((await Take("audio.tap"))["value"] is null, "Mismatched host stream rejected and detached");
    _ = await Take("ui.set_view");

    // Start valid real WASAPI render stream with extended ring header and muted non-zero PCM.
    await UiEvent("toggle", "onClick");
    var tap = await Take("audio.tap"); _ = await Take("ui.set_view");
    using var map = MemoryMappedFile.CreateNew(uniq + "-pcm", 192 + 8192 * 8);
    using var mem = map.CreateViewAccessor();
    using var evt = new EventWaitHandle(false, EventResetMode.AutoReset, uniq + "-event");
    mem.Write(0, 0x31525253u); // SRR1
    mem.Write(4, 8192);
    mem.Write(8, 1u);          // extended header telemetry bit
    mem.Write(72, 3L);         // host drops telemetry = 3

    await Send(new { type = "open", node = "tap", stream = "good", map = uniq + "-pcm", signal = uniq + "-event", payload = new { kind = "device", source = "device:" + devices[0] } });
    await Send(new { type = "reply", id = (string?)tap["id"], ok = true });

    var readyView = await Take("ui.set_view");
    var navLive = await Take("ui.patch_nav");
    Check((string?)navLive["ui"]!["badge"] == "LIVE", "Sidebar LIVE badge set via ui.patch_nav");
    Check((string?)FindById(readyView["ui"]!["root"], "toggle")?["text"] == "停止跟播", "Real WASAPI endpoint opens and starts");

    await Send(new { type = "ui.resume", id = "endpoint" });
    // Feed 4,800 frames of 0.25f PCM while muted (exercises SIMD sanitize & mute path silently).
    for (int s = 0; s < 4800 * 2; s++) mem.Write(192 + s * 4, 0.25f);
    for (long i = 480; i <= 4800; i += 480)
    {
        if (i == 2400) mem.Write(72, 4L);
        mem.Write(64, i);
        evt.Set();
        await Task.Delay(35, ct);
    }
    Check(mem.ReadInt64(128) == 4800, "Shared-memory consumer drains 4,800 PCM frames");

    var livePatch = await Take("ui.patch_state");
    Check(((string?)livePatch["ui"]?["telemetry"])?.Contains("4") == true, "Extended ring telemetry reports updated host drop count via ui.patch_state");

    await Send(new { type = "ui.suspend", id = "endpoint" });
    _ = await Take("heartbeat");

    await Send(new { type = "close", stream = "good" });
    Check((await Take("audio.tap"))["value"] is null, "Host close detaches stream");
    _ = await Take("ui.set_view");
    var navClear = await Take("ui.patch_nav");
    Check((string?)navClear["ui"]!["badge"] == "", "Sidebar LIVE badge cleared on stop");

    var sw = Stopwatch.StartNew();
    await Send(new { type = "shutdown" });
    await p.WaitForExitAsync(ct);
    sw.Stop();
    Check(p.ExitCode == 0 && sw.ElapsedMilliseconds < 500, $"Clean native exit within 500 ms ({sw.ElapsedMilliseconds} ms)");
}
finally
{
    if (!p.HasExited) { p.Kill(); p.WaitForExit(3000); }
    if (Directory.Exists(config)) Directory.Delete(config, true);
}
