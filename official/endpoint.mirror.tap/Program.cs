using System.IO.MemoryMappedFiles;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using NAudio.CoreAudioApi;
using NAudio.Wave;

internal sealed unsafe class Ring
{
    internal const int Capacity = 8192, Header = 192, Bytes = Header + Capacity * 8;
    internal static int Drain(byte* ptr, byte[] samples, out bool backlog)
    {
        if (*(uint*)ptr != 0x31525253 || *(uint*)(ptr + 4) != Capacity) throw new IOException("宿主音频缓冲格式不匹配");
        long r = Volatile.Read(ref *(long*)(ptr + 128));
        long w = Volatile.Read(ref *(long*)(ptr + 64));
        if (r < 0 || w < r || w-r > Capacity) throw new IOException("宿主音频缓冲游标异常");
        int count = (int)(w-r);
        backlog = count >= 7680;
        var dst = System.Runtime.InteropServices.MemoryMarshal.Cast<byte,float>(samples.AsSpan(0, count * 8));
        for (int i = 0; i < dst.Length; i++)
        {
            float sample = ((float*)(ptr+Header))[(((int)r*2+i) & (Capacity*2-1))];
            dst[i] = float.IsFinite(sample) ? Math.Clamp(sample,-1,1) : 0;
        }
        if (count > 0) Volatile.Write(ref *(long*)(ptr + 128), w);
        return count * 8;
    }
}
internal sealed class Mirror : IDisposable
{
    readonly MMDeviceEnumerator devices = new();
    readonly CancellationTokenSource cancel = new();
    MMDevice? source, target;
    WasapiOut? render;
    Exception? fault;
    int received, congested;
    public bool Received => Volatile.Read(ref received) != 0;
    public bool Congested => Volatile.Read(ref congested) != 0;
    public Exception? Fault => Volatile.Read(ref fault);
    void Fail(Exception e) { if (!cancel.IsCancellationRequested) Interlocked.CompareExchange(ref fault,e,null); }
    Task? consumer;
    public void Start(string a, string b, string mapName, string signalName)
    {
        if (string.IsNullOrWhiteSpace(a) || string.IsNullOrWhiteSpace(b) || string.Equals(a,b,StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("请选择两台不同的播放设备");
        source = devices.GetDevice(a); target = devices.GetDevice(b);
        if(source.DataFlow != DataFlow.Render || target.DataFlow != DataFlow.Render) throw new IOException("仅支持播放设备");
        CheckDevices();
        var pcm = new BufferedWaveProvider(WaveFormat.CreateIeeeFloatWaveFormat(48000,2)) { BufferDuration = TimeSpan.FromMilliseconds(230), DiscardOnBufferOverflow = true, ReadFully = true };
        var map = MemoryMappedFile.OpenExisting(mapName, MemoryMappedFileRights.ReadWrite);
        EventWaitHandle? signal = null;
        MemoryMappedViewAccessor? view = null;
        try
        {
            signal = EventWaitHandle.OpenExisting(signalName);
            view = map.CreateViewAccessor(0,Ring.Bytes,MemoryMappedFileAccess.ReadWrite);
            render = new WasapiOut(target, AudioClientShareMode.Shared, true, 45);
            render.Init(pcm);
            render.PlaybackStopped += (_,e) => Fail(e.Exception ?? new IOException("跟播设备播放已停止"));
            render.Play();
            var signalOwned = signal; var viewOwned = view;
            consumer = Task.Factory.StartNew(() => ReadRing(map,viewOwned,signalOwned,pcm), CancellationToken.None,TaskCreationOptions.LongRunning,TaskScheduler.Default);
        }
        catch { view?.Dispose(); signal?.Dispose(); map.Dispose(); throw; }
    }
    unsafe void ReadRing(MemoryMappedFile map, MemoryMappedViewAccessor view, EventWaitHandle signal, BufferedWaveProvider pcm)
    {
        using(map) using(view) using(signal)
        try
        {
            byte* ptr = null;
            view.SafeMemoryMappedViewHandle.AcquirePointer(ref ptr);
            try
            {
                var data = new byte[Ring.Capacity*8];
                WaitHandle[] wait = [cancel.Token.WaitHandle, signal];
                while (!cancel.IsCancellationRequested)
                {
                    int n = Ring.Drain(ptr+view.PointerOffset,data,out var backlog);
                    if(n>0)
                    {
                        if (backlog || pcm.BufferedDuration.TotalMilliseconds > 170)
                        {
                            pcm.ClearBuffer();
                            Volatile.Write(ref congested,1);
                        }
                        pcm.AddSamples(data,0,n);
                        Volatile.Write(ref received,1);
                    }
                    if (WaitHandle.WaitAny(wait,100)==0) break;
                }
            }
            finally { view.SafeMemoryMappedViewHandle.ReleasePointer(); }
        }
        catch(Exception e) { Fail(e); }
    }
    public void CheckDevices()
    {
        if(source?.State != DeviceState.Active || target?.State != DeviceState.Active) throw new IOException("播放设备已断开");
    }
    public void Dispose()
    {
        cancel.Cancel();
        try { consumer?.GetAwaiter().GetResult(); } catch { }
        try { render?.Stop(); } catch { }
        try { render?.Dispose(); } catch { }
        source?.Dispose(); target?.Dispose(); devices.Dispose(); cancel.Dispose();
    }
}
internal sealed class App(Stream pipe, Func<Dictionary<string,string>>? testDevices = null)
{
    readonly StreamReader input = new(pipe,new UTF8Encoding(false),false,4096,true);
    readonly StreamWriter output = new(pipe,new UTF8Encoding(false),4096,true) { AutoFlush=true, NewLine="\n" };
    string a="", b="", dir="", label="未开启"; Mirror? engine; bool showHelp;
    bool tapSupported;
    string? request, activeStream;
    long requestAt;
    int opened;
    bool wrongSource;
    (string Stream, string Map, string Signal) opening;
    const string Sink = "tap";
    Dictionary<string,string> options = new(StringComparer.Ordinal);
    static string Str(JsonElement j,string name)=>j.TryGetProperty(name,out var v)&&v.ValueKind==JsonValueKind.String?v.GetString()??"":"";
    async Task Send(object v)=>await output.WriteLineAsync(JsonSerializer.Serialize(v)).WaitAsync(TimeSpan.FromSeconds(2));
    void Load()
    {
        try { if(dir.Length==0)return; var p=Path.Combine(dir,"selection.json"); if(!File.Exists(p)||new FileInfo(p).Length>8192)return;
            using var doc=JsonDocument.Parse(File.ReadAllText(p)); a=Str(doc.RootElement,"a"); b=Str(doc.RootElement,"b");
        } catch { a=b=""; }
    }
    bool Save()
    {
        try { if(dir.Length==0)return false; var p=Path.Combine(dir,"selection.json");
            File.WriteAllText(p+".tmp",JsonSerializer.Serialize(new {a,b})); File.Move(p+".tmp",p,true);return true;
        } catch {return false;}
    }
    string Desc(string id)
    {
        if(id.Length==0)return "未选择";
        try { using var mm=new MMDeviceEnumerator(); using var dev=mm.GetDevice(id);return dev.State==DeviceState.Active?dev.FriendlyName:"已断开 · "+dev.FriendlyName; }
        catch {return "所选设备不可用";}
    }
    void Enumerate()
    {
        if(testDevices!=null){options=testDevices();return;}
        var fresh=new Dictionary<string,string>(StringComparer.Ordinal);
        try
        {
            using var mm=new MMDeviceEnumerator();
            var endpoints=mm.EnumerateAudioEndPoints(DataFlow.Render,DeviceState.Active);
            foreach (var device in endpoints)
            {
                using(device)
                {
                    if(fresh.Count>=63) continue;
                    string name=device.FriendlyName;
                    if(name.Length>52)name=name[..52];
                    string key=$"{fresh.Count+1:D2} · {name}";
                    fresh.Add(key,device.ID);
                }
            }
        } catch {fresh.Clear();}
        options=fresh;
    }
    object Picker(string id,string selected)
    {
        string name=options.FirstOrDefault(v=>string.Equals(v.Value,selected,StringComparison.OrdinalIgnoreCase)).Key ?? "请选择";
        return new{type="select",id,height=36,text=name,value=name,options=new[]{"请选择"}.Concat(options.Keys).ToArray(),onChange=id,disabled=options.Count==0};
    }
    object Endpoint(string id, string title, string picked, string role)
    {
        bool missing = picked.Length != 0 && !options.Values.Contains(picked, StringComparer.OrdinalIgnoreCase);
        var items = new List<object>{
            new {type="row",height=24,gap=9,children=new object[]{
                new {type="icon",icon="Speaker",width=18,height=20,style=new{color="@accent"}},
                new {type="text",text=title,weight=1,wrap=true,style=new{fontSize=15,fontWeight=600}},
                new {type="badge",text=role}
            }},
            Picker(id,picked)
        };
        if (missing) items.Add(new{type="text",height=32,text=Desc(picked),wrap=true,style=new{color="@fail"}});
        return new {type="card",height=missing?136:96,padding=12,gap=8,style=new{background="@surface.alt",border="@border",stroke=1,radius=10,clip=true},children=items};
    }
    async Task View()
    {
        bool active = engine != null;
        bool waiting = request != null;
        bool valid = a.Length != 0 && b.Length != 0 && !string.Equals(a,b,StringComparison.OrdinalIgnoreCase)
            && options.Values.Contains(a,StringComparer.OrdinalIgnoreCase) && options.Values.Contains(b,StringComparer.OrdinalIgnoreCase);
        bool failed = label.StartsWith("启动失败",StringComparison.Ordinal) || label.StartsWith("已停止 ·",StringComparison.Ordinal);
        var nodes = new List<object>{
            new {type="row",gap=8,children=new object[]{
                new {type="text",text="设备跟播",weight=1,wrap=true,style=new{fontSize=21,fontWeight=650}},
                new {type="badge",text=active?(engine!.Received?"跟播已连接":"已连接 · 等待音频"):waiting?"正在连接":failed?"需要检查":"未开启",
                    style=new{color=active?"@success":failed?"@fail":"@text.secondary"}}
            }},
            Endpoint("source","原播放设备",a,"来源"),
            new {type="row", height=24,gap=8,children=new object[]{
                new {type="text",text="↓",width=24,style=new{fontSize=18,color=active?"@accent":"@text.secondary"}},
                new {type="text",text="将原设备的声音复制到",weight=1,wrap=true,style=new{fontSize=12,color="@text.secondary"}}
            }},
            Endpoint("destination","跟播设备",b,"目标"),
            new {type="accent_button",id="toggle",text=(active||waiting)?"停止跟播":"开始跟播",onClick="toggle",height=36,disabled=!active&&!waiting&&(!tapSupported||!valid)}
        };
        if (label != "未开启" && label != "跟播已启动" && label != "跟播已连接")
            nodes.Add(new {type="text",text=label,wrap=true,autoHeight=true,style=new{color=failed?"@fail":"@text.secondary"}});
        nodes.Add(new {type="row",gap=8,wrap=true,children=new object[]{
            new {type="secondary_button",id="refresh",text="刷新设备",onClick="refresh",width=94,height=30},
            new {type="secondary_button",id="help",text=showHelp?"收起说明":"使用说明",onClick="help",width=94,height=30}
        }});
        if(showHelp) nodes.Add(new {type="text",autoHeight=true,text="不改变原设备播放或系统默认。经授权可在关掉面板后继续；退出或停用即停止。不要在路由画布手动连接本插件的内部采集节点。",wrap=true,style=new{color="@text.secondary"}});
        await Send(new {type="ui.set_view",id="endpoint",ui=new {slot="main.sidebar",title="设备跟播",nav=new{icon="Speaker"},
            root=new {type="scroll",padding=16,gap=10,style=new{background="@surface.card"},children=nodes}}});
    }
    void Stop(string why) {var e=engine;engine=null;request=null;activeStream=null;opened=0;wrongSource=false;opening=default;e?.Dispose();label=why;}
    async Task StopTap(string why)
    {
        bool subscribed = request != null || activeStream != null;
        Stop(why);
        if(subscribed) await Send(new {type="audio.tap",id="stop"+Guid.NewGuid().ToString("N"),node=Sink});
    }
    async Task TapReply(JsonElement j)
    {
        if (request==null || Str(j,"id")!=request) return;
        if (Str(j,"type")!="reply" || !j.TryGetProperty("ok",out var ok) || ok.ValueKind!=JsonValueKind.True || opened!=1 || wrongSource)
        {
            await StopTap(wrongSource ? "启动失败 · 宿主返回的音频流不是所选原播放设备" : opened>1 ? "启动失败 · 收到多个音频流，请移除手动路由后重试" : "启动失败 · 宿主未授予后台采集或未打开音频流");
            await View(); return;
        }
        try
        {
            if(string.IsNullOrEmpty(opening.Stream)||string.IsNullOrEmpty(opening.Map)||string.IsNullOrEmpty(opening.Signal)) throw new IOException("音频流参数不完整");
            var candidate=new Mirror();engine=candidate;
            candidate.Start(a,b,opening.Map,opening.Signal);activeStream=opening.Stream;request=null;opening=default;opened=0;
            label="跟播已启动";
        }
        catch(Exception e) { await StopTap("启动失败 · "+e.Message); }
        await View();
    }
    async Task RunClick(JsonElement j)
    {
        string action=Str(j,"text"), node=Str(j,"node"), verb=Str(j,"verb");
        if(verb=="change" && (node=="source" || node=="destination" || action=="source" || action=="destination"))
        {
            string value=Str(j,"value");
            if(value=="请选择")value="";
            else if(options.TryGetValue(value,out var selected))value=selected;
            else return;
            await StopTap("未开启 · 已更改设备");
            if(node=="source"||action=="source")a=value;else b=value;
            if(!Save()) label+=" · 无法保存选择";
            if(string.Equals(a,b,StringComparison.OrdinalIgnoreCase)) label="请选择两台不同的播放设备";
            await View(); return;
        }
        if(node=="help" && verb=="onClick"){showHelp=!showHelp;await View();return;}
        if(node=="refresh" && verb=="onClick")
        {
            Enumerate();
            if ((engine!=null || request!=null) &&
                (!options.Values.Contains(a,StringComparer.OrdinalIgnoreCase) ||
                 !options.Values.Contains(b,StringComparer.OrdinalIgnoreCase)))
                await StopTap("已停止 · 所选播放设备已断开");
            await View(); return;
        }
        if(node!="toggle" || verb!="onClick")return;
        if(engine!=null||request!=null){await StopTap("已停止"); await View();return;}
        if(a.Length==0||b.Length==0||string.Equals(a,b,StringComparison.OrdinalIgnoreCase)){label="请选择两个不同的播放设备";await View();return;}
        if(!tapSupported || !options.Values.Contains(a,StringComparer.OrdinalIgnoreCase) || !options.Values.Contains(b,StringComparer.OrdinalIgnoreCase)) return;
        request="tap"+Guid.NewGuid().ToString("N");requestAt=Environment.TickCount64;label="等待宿主建立后台音频流";
        await Send(new {type="audio.tap",id=request,node=Sink,value="device:"+a,ui=new{background=true}});
        await View();
    }
    static bool Has(JsonElement j,string array,string value) =>
        j.TryGetProperty(array,out var list)&&list.ValueKind==JsonValueKind.Array&&list.EnumerateArray().Any(v=>v.ValueKind==JsonValueKind.String&&v.GetString()==value);
    public async Task Run(string token)
    {
        try
        {
            await Send(new{type="hello",api=1,token});
            Task<string?> pending=input.ReadLineAsync(); long ping=Environment.TickCount64; bool registered=false;
            for(;;)
            {
                if(await Task.WhenAny(pending,Task.Delay(1000))==pending)
                {
                    var line=await pending; if(line==null || line.Length>1048576)break;
                    using var doc=JsonDocument.Parse(line);var j=doc.RootElement;
                    switch(Str(j,"type"))
                    {
                        case "configure" when !registered:
                            dir=Str(j,"data");Load();Enumerate();requestAt=Environment.TickCount64;await Send(new{type="register",verb="host.describe",nodes=new[]{Sink}});registered=true;label="正在核对宿主支持";await View();break;
                        case "shutdown":return;
                        case "host.capabilities" when registered:
                            tapSupported=j.TryGetProperty("capabilities",out var caps) && Has(caps,"features","audio.tap") && Has(caps,"permissions","audio.background");
                            if(engine==null&&request==null)label=tapSupported?"未开启":"此宿主不支持后台端点采集，请使用兼容旧版";
                            await View();break;
                        case "open" when registered && Str(j,"node")==Sink:
                            if(request!=null)
                            {
                                opened++;
                                if (j.TryGetProperty("payload", out var metadata) && metadata.ValueKind!=JsonValueKind.Null)
                                {
                                    wrongSource |= metadata.ValueKind!=JsonValueKind.Object ||
                                        Str(metadata,"kind")!="device" ||
                                        !string.Equals(Str(metadata,"source"),"device:"+a,StringComparison.OrdinalIgnoreCase);
                                }
                                opening=(Str(j,"stream"),Str(j,"map"),Str(j,"signal"));
                            }
                            break;
                        case "close" when registered:
                            var closed=Str(j,"stream");
                            if(closed.Length!=0 && (closed==activeStream || request!=null && opened!=0 && closed==opening.Stream)){await StopTap("已停止 · 宿主断开了音频流");await View();}
                            break;
                        case "reply" or "ui.error" when registered:await TapReply(j);break;
                        case "ui.event" when registered && Str(j,"id")=="endpoint":await RunClick(j);break;
                    }
                    pending=input.ReadLineAsync();
                }
                if(Environment.TickCount64-ping>=3500){await Send(new{type="heartbeat"});ping=Environment.TickCount64;}
                if(registered&&!tapSupported&&label=="正在核对宿主支持"&&Environment.TickCount64-requestAt>4000){label="未确认宿主支持，请更新 Beta 或继续使用 1.1";await View();}
                if(request!=null&&Environment.TickCount64-requestAt>5000){await StopTap("启动失败 · 等待宿主音频流超时");await View();}
                if(engine!=null)
                {
                    try { if(engine.Fault is {} fault)throw fault;engine.CheckDevices();
                        if(engine.Congested && !label.Contains("缓冲积压")){label="音频缓冲积压，已清除旧数据；可能短暂跳音";await View();}
                        else if(engine.Received && label=="跟播已启动"){label="跟播已连接";await View();}
                    }
                    catch(Exception e){await StopTap("已停止 · "+e.Message);await View();}
                }
            }
        }
        finally {Stop("已退出");}
    }
}
internal static class Program
{
    public static async Task<int> Main()
    {
        var pipe=Environment.GetEnvironmentVariable("SR_PLUGIN_PIPE");var token=Environment.GetEnvironmentVariable("SR_PLUGIN_TOKEN");
        if(string.IsNullOrEmpty(pipe)||string.IsNullOrEmpty(token))return 2;
        try { using var client=new NamedPipeClientStream(".",pipe,PipeDirection.InOut,PipeOptions.Asynchronous); await client.ConnectAsync(3000);await new App(client).Run(token);return 0; }
        catch { return 3; }
    }
}
