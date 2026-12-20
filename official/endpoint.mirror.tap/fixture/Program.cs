using System.Diagnostics;
using System.IO.MemoryMappedFiles;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

var uniq="EndpointMirror-AotTest-"+Guid.NewGuid().ToString("N");
var config=Path.GetFullPath(Path.Combine("fixture-config",uniq));
Directory.CreateDirectory(config);
using var deadline=new CancellationTokenSource(TimeSpan.FromSeconds(25));
var ct=deadline.Token;
using var pipe=new NamedPipeServerStream(uniq,PipeDirection.InOut,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous);
var start=new ProcessStartInfo(Path.GetFullPath(args[0])) { UseShellExecute=false, CreateNoWindow=true };
start.Environment["SR_PLUGIN_PIPE"]=uniq;
start.Environment["SR_PLUGIN_TOKEN"]="isolated-aot-test";
using var p=Process.Start(start)??throw new Exception("create process");
try
{
    await pipe.WaitForConnectionAsync(ct);
    using var reader=new StreamReader(pipe,Encoding.UTF8,leaveOpen:true);
    using var writer=new StreamWriter(pipe,new UTF8Encoding(false),leaveOpen:true){AutoFlush=true};
    async Task Send(object item) => await writer.WriteLineAsync(JsonSerializer.Serialize(item).AsMemory(),ct);
    async Task<JsonNode> Take(string type)
    {
        while(await reader.ReadLineAsync(ct) is {} s)
        {
            var j=JsonNode.Parse(s)!;
            if((string?)j["type"]==type)return j;
        }
        throw new Exception("pipe EOF before "+type);
    }
    void Check(bool cond,string test)
    {
        if(!cond)throw new Exception(test);
        Console.WriteLine("PASS "+test);
    }
    var hello=await Take("hello");
    Check((string?)hello["token"]=="isolated-aot-test","Native EXE connects on actual named pipe and sends hello");
    await Send(new{type="configure",data=config});
    Check((string?)(await Take("register"))["nodes"]![0]=="tap","Register advertises audio sink");
    JsonNode Root(JsonNode v) => v["ui"]!["root"]!;
    JsonNode Node(JsonNode v,string id) => v.AsArray().Single(j=>(string?)j?["id"]==id)!;
    var view=Root(await Take("ui.set_view"));
    var cards=view["children"]!.AsArray().Where(j=>(string?)j?["type"]=="card").Select(j=>j!).ToArray();
    Check(view["style"]==null&&cards.Length==2&&cards.All(c=>(string?)c["style"]?["background"]=="#26808080"),"Transparent root and translucent cards retained");
    var options=Node(cards[0]["children"]!,"source")["options"]!.AsArray().Skip(1).Select(x=>x!.GetValue<string>()).ToArray();
    Check(options.Length>=2,"Windows enumerates >=2 active playback endpoints");
    await Send(new{type="host.capabilities",capabilities=new{features=new[]{"audio.tap"},permissions=new[]{"audio.background"}}});
    _=await Take("ui.set_view");
    async Task Click(string node,string? value=null)
    {
        await Send(new{type="ui.event",id="endpoint",node,verb=value is null?"onClick":"change",value});
    }
    await Click("source",options[0]); _=await Take("ui.set_view");
    await Click("destination",options[1]); _=await Take("ui.set_view");
    var selection=JsonNode.Parse(File.ReadAllText(Path.Combine(config,"selection.json")))!;
    string source=(string)selection["a"]!;
    Check(source.Length>0&&(string?)selection["b"]!=source,"Distinct endpoint IDs persist in isolated config");
    await Click("toggle");
    var tap=await Take("audio.tap"); _=await Take("ui.set_view");
    Check((string?)tap["value"]=="device:"+source&&tap["ui"]!["background"]!.GetValue<bool>(),"Only selected render source is tapped");
    var request=(string)tap["id"]!;
    await Send(new{type="open",node="tap",stream="bad",map="unused",signal="unused",payload=new{kind="device",source="device:wrong"}});
    await Send(new{type="reply",id=request,ok=true});
    Check((await Take("audio.tap"))["value"] is null,"Mismatched host stream rejected and detached"); _=await Take("ui.set_view");
    await Click("toggle"); tap=await Take("audio.tap"); _=await Take("ui.set_view");
    using var map=MemoryMappedFile.CreateNew(uniq+"-pcm",192+8192*8);
    using var mem=map.CreateViewAccessor();
    using var evt=new EventWaitHandle(false,EventResetMode.AutoReset,uniq+"-event");
    mem.Write(0,0x31525253u); mem.Write(4,8192);
    await Send(new{type="open",node="tap",stream="good",map=uniq+"-pcm",signal=uniq+"-event",payload=new{kind="device",source="device:"+source}});
    await Send(new{type="reply",id=(string?)tap["id"],ok=true});
    var ready=Root(await Take("ui.set_view"));
    Check(!(bool)Node(ready["children"]!,"toggle")["disabled"]! && (string?)Node(ready["children"]!,"toggle")["text"]=="\u505c\u6b62\u8ddf\u64ad","Real WASAPI endpoint opens and starts");
    for(long i=480;i<=4800;i+=480){mem.Write(64,i);evt.Set();await Task.Delay(45,ct);}
    Check(mem.ReadInt64(128)==4800,"Real shared-memory consumer drains 4,800 silent PCM frames");
    var active=Root(await Take("ui.set_view"));
    Check((string?)Node(active["children"]!,"toggle")["text"]=="\u505c\u6b62\u8ddf\u64ad","WASAPI event loop remains active after consuming PCM");
    _=await Take("heartbeat");
    await Send(new{type="close",stream="good"});
    Check((await Take("audio.tap"))["value"] is null,"Host close detaches stream");
    _=await Take("ui.set_view");
    await Send(new{type="shutdown"});
    await p.WaitForExitAsync(ct);
    Check(p.ExitCode==0,"Clean native exit");
}
finally
{
    if(!p.HasExited){p.Kill();p.WaitForExit(3000);}
    foreach(var f in new[]{"selection.json","selection.json.tmp"})File.Delete(Path.Combine(config,f));
    Directory.Delete(config);
}
