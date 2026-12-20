using System.Collections;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using NAudio.Wave;

internal static class Wire
{
    internal static Dictionary<string,object?> Object((string Key, object? Value)[] fields)
    {
        var values = new Dictionary<string,object?>(fields.Length, StringComparer.Ordinal);
        foreach (var (key, value) in fields) values.Add(key,value);
        return values;
    }

    internal static string Encode(object? value)
    {
        using var stream = new MemoryStream();
        using (var w = new Utf8JsonWriter(stream)) Write(w,value);
        return Encoding.UTF8.GetString(stream.GetBuffer().AsSpan(0,(int)stream.Length));
    }

    static void Write(Utf8JsonWriter w, object? value)
    {
        switch(value)
        {
            case null: w.WriteNullValue(); break;
            case string s: w.WriteStringValue(s); break;
            case bool b: w.WriteBooleanValue(b); break;
            case int n: w.WriteNumberValue(n); break;
            case Dictionary<string,object?> d:
                w.WriteStartObject();
                foreach (var (k,v) in d) { w.WritePropertyName(k); Write(w,v); }
                w.WriteEndObject();
                break;
            case IEnumerable seq:
                w.WriteStartArray();
                foreach (var item in seq) Write(w,item);
                w.WriteEndArray();
                break;
            default: throw new InvalidOperationException("Unsupported wire value.");
        }
    }
}

internal static unsafe class CoreAudio
{
    static readonly Guid EnumeratorClass = new("BCDE0395-E52F-467C-8E3D-C4579291692E");
    static readonly Guid EnumeratorId = new("A95664D2-9614-4F35-A746-DE8DB63617E6");
    static readonly Guid EndpointId = new("1BE09788-6894-4089-8586-9A2A6C265AC5");
    internal static readonly Guid ClientId = new("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2");
    internal static readonly Guid RenderId = new("F294ACFC-3146-4483-A7BF-ADDCA7C260E2");
    static readonly Guid FriendlyNameKey = new("A45C254E-DF1C-4EFD-8020-67D146A850E0");

    [DllImport("ole32.dll")] static extern int CoInitializeEx(nint reserved,uint mode);
    [DllImport("ole32.dll")] static extern void CoUninitialize();
    [DllImport("ole32.dll")] static extern int CoCreateInstance(Guid* cls,nint outer,uint context,Guid* iid,nint* obj);
    [DllImport("ole32.dll")] static extern void CoTaskMemFree(nint p);
    [DllImport("ole32.dll")] static extern int PropVariantClear(PropVariant* p);

    [StructLayout(LayoutKind.Sequential)] struct PropertyKey { internal Guid Id; internal uint Pid; }
    [StructLayout(LayoutKind.Explicit,Size=24)] struct PropVariant
    {
        [FieldOffset(0)] internal ushort Type;
        [FieldOffset(8)] internal nint Ptr;
    }

    internal readonly struct Apartment : IDisposable
    {
        readonly bool uninitialize;
        public Apartment()
        {
            int hr = CoInitializeEx(0,0);
            if (hr != unchecked((int)0x80010106)) Check(hr,"CoInitializeEx");
            uninitialize = hr >= 0;
        }
        public void Dispose() { if(uninitialize) CoUninitialize(); }
    }

    internal static void Check(int hr,string action)
    {
        if(hr<0) throw new COMException($"{action} (0x{hr:X8})",hr);
    }
    internal static nint Method(nint p,int i) => (*(nint**)p)[i];
    internal static void Release(nint p)
    {
        if(p!=0) ((delegate* unmanaged[Stdcall]<nint,uint>)Method(p,2))(p);
    }
    internal static nint Enumerator()
    {
        Guid cls=EnumeratorClass,iid=EnumeratorId;
        nint p=0; Check(CoCreateInstance(&cls,0,1,&iid,&p),"MMDeviceEnumerator");
        return p;
    }
    internal static nint GetDevice(nint e,string id)
    {
        nint p=0;
        fixed(char* chars=id) Check(((delegate* unmanaged[Stdcall]<nint,char*,nint*,int>)Method(e,5))(e,chars,&p),"GetDevice");
        return p;
    }
    static bool IsRender(nint p)
    {
        Guid iid=EndpointId;
        nint ep=0; int flow=-1;
        Check(((delegate* unmanaged[Stdcall]<nint,Guid*,nint*,int>)Method(p,0))(p,&iid,&ep),"IMMEndpoint");
        try
        {
            Check(((delegate* unmanaged[Stdcall]<nint,int*,int>)Method(ep,3))(ep,&flow),"GetDataFlow");
            return flow==0;
        }
        finally { Release(ep); }
    }
    static bool Active(nint p)
    {
        uint state=0;
        Check(((delegate* unmanaged[Stdcall]<nint,uint*,int>)Method(p,6))(p,&state),"GetState");
        return state==1;
    }
    internal static bool IsActive(string id)
    {
        using var com=new Apartment();
        nint e=Enumerator(),p=0;
        try { p=GetDevice(e,id); return Active(p)&&IsRender(p); }
        finally { Release(p); Release(e); }
    }
    static string Id(nint p)
    {
        nint name=0;Check(((delegate* unmanaged[Stdcall]<nint,nint*,int>)Method(p,5))(p,&name),"GetId");
        try { return Marshal.PtrToStringUni(name)??""; }
        finally { CoTaskMemFree(name); }
    }
    static string Name(nint p)
    {
        nint store=0;
        Check(((delegate* unmanaged[Stdcall]<nint,uint,nint*,int>)Method(p,4))(p,0,&store),"OpenPropertyStore");
        PropertyKey key=new(){Id=FriendlyNameKey,Pid=14};
        PropVariant v=default;
        try
        {
            Check(((delegate* unmanaged[Stdcall]<nint,PropertyKey*,PropVariant*,int>)Method(store,5))(store,&key,&v),"GetValue");
            return v.Type==31 ? Marshal.PtrToStringUni(v.Ptr)??Id(p) : Id(p);
        }
        finally { _=PropVariantClear(&v); Release(store); }
    }
    internal static (bool Active,string Name) Describe(string id)
    {
        using var com=new Apartment();
        nint e=Enumerator(),p=0;
        try { p=GetDevice(e,id); return (Active(p)&&IsRender(p),Name(p)); }
        finally { Release(p); Release(e); }
    }
    internal static List<(string Id,string Name)> Enumerate()
    {
        using var com=new Apartment();
        nint e=Enumerator(),list=0;
        try
        {
            Check(((delegate* unmanaged[Stdcall]<nint,int,uint,nint*,int>)Method(e,3))(e,0,1,&list),"EnumAudioEndpoints");
            uint count=0;
            Check(((delegate* unmanaged[Stdcall]<nint,uint*,int>)Method(list,3))(list,&count),"GetCount");
            var result=new List<(string,string)>();
            for(uint i=0;i<count&&result.Count<63;i++)
            {
                nint p=0;
                Check(((delegate* unmanaged[Stdcall]<nint,uint,nint*,int>)Method(list,4))(list,i,&p),"Item");
                try { result.Add((Id(p),Name(p))); }
                finally { Release(p); }
            }
            return result;
        }
        finally { Release(list); Release(e); }
    }
}

internal sealed unsafe class NativeOutput(string endpoint, BufferedWaveProvider pcm, Action<Exception> fault) : IDisposable
{
    [StructLayout(LayoutKind.Sequential,Pack=2)]
    struct Format
    {
        internal ushort Tag, Channels;
        internal uint Rate, AvgBytes;
        internal ushort Align, Bits, Extra;
    }

    readonly ManualResetEvent stop=new(false);
    readonly TaskCompletionSource initialized=new(TaskCreationOptions.RunContinuationsAsynchronously);
    Thread? worker;

    internal void Start()
    {
        worker=new Thread(() => { try { Render(); } catch(Exception ex) { if(!initialized.TrySetException(ex) && !stop.WaitOne(0)) fault(ex); } }){IsBackground=true,Name="EndpointMirror WASAPI"};
        worker.Start();
        initialized.Task.WaitAsync(TimeSpan.FromSeconds(4)).GetAwaiter().GetResult();
    }

    void Render()
    {
        using var ready=new AutoResetEvent(false);
        using var com=new CoreAudio.Apartment();
        nint e=0,device=0,client=0,sink=0;
        bool started=false;
        try
        {
            e=CoreAudio.Enumerator(); device=CoreAudio.GetDevice(e,endpoint);
            Guid iid=CoreAudio.ClientId;
            CoreAudio.Check(((delegate* unmanaged[Stdcall]<nint,Guid*,uint,nint,nint*,int>)CoreAudio.Method(device,3))(device,&iid,1,0,&client),"Activate IAudioClient");
            Format f=new(){Tag=3,Channels=2,Rate=48000,AvgBytes=384000,Align=8,Bits=32};
            const uint eventCallback=0x00040000,autoConvertPcm=0x80000000,quality=0x08000000;
            CoreAudio.Check(((delegate* unmanaged[Stdcall]<nint,int,uint,long,long,Format*,Guid*,int>)CoreAudio.Method(client,3))(client,0,eventCallback|autoConvertPcm|quality,450000,0,&f,null),"Initialize shared PCM");
            CoreAudio.Check(((delegate* unmanaged[Stdcall]<nint,nint,int>)CoreAudio.Method(client,13))(client,ready.SafeWaitHandle.DangerousGetHandle()),"SetEventHandle");
            uint frames=0;
            CoreAudio.Check(((delegate* unmanaged[Stdcall]<nint,uint*,int>)CoreAudio.Method(client,4))(client,&frames),"GetBufferSize");
            if(frames==0 || frames>480000) throw new IOException("Unexpected WASAPI buffer size.");
            iid=CoreAudio.RenderId;
            CoreAudio.Check(((delegate* unmanaged[Stdcall]<nint,Guid*,nint*,int>)CoreAudio.Method(client,14))(client,&iid,&sink),"GetService render");
            var bytes=new byte[checked((int)frames*8)];
            Fill(sink,frames,bytes,prime:true);
            CoreAudio.Check(((delegate* unmanaged[Stdcall]<nint,int>)CoreAudio.Method(client,10))(client),"Start WASAPI");
            started=true;
            initialized.TrySetResult();
            WaitHandle[] handles=[stop,ready];
            while(true)
            {
                var signal=WaitHandle.WaitAny(handles,2000);
                if(signal==0) return;
                if(signal==WaitHandle.WaitTimeout) throw new IOException("WASAPI render event timed out.");
                uint padding=0;
                CoreAudio.Check(((delegate* unmanaged[Stdcall]<nint,uint*,int>)CoreAudio.Method(client,6))(client,&padding),"GetCurrentPadding");
                if(padding>frames) throw new IOException("Invalid WASAPI padding.");
                if(padding<frames) Fill(sink,frames-padding,bytes,prime:false);
            }
        }
        catch(Exception ex)
        {
            if(!initialized.TrySetException(ex) && !stop.WaitOne(0)) fault(ex);
        }
        finally
        {
            if(started) _=((delegate* unmanaged[Stdcall]<nint,int>)CoreAudio.Method(client,11))(client);
            CoreAudio.Release(sink); CoreAudio.Release(client); CoreAudio.Release(device); CoreAudio.Release(e);
        }
    }

    void Fill(nint sink,uint frames,byte[] bytes,bool prime)
    {
        var n=checked((int)frames*8);
        int read=prime?0:pcm.Read(bytes,0,n);
        byte* target=null;
        CoreAudio.Check(((delegate* unmanaged[Stdcall]<nint,uint,byte**,int>)CoreAudio.Method(sink,3))(sink,frames,&target),"GetBuffer render");
        if(read>0)
        {
            var span=new Span<byte>(target,n);
            bytes.AsSpan(0,read).CopyTo(span);
            span[read..].Clear();
        }
        CoreAudio.Check(((delegate* unmanaged[Stdcall]<nint,uint,uint,int>)CoreAudio.Method(sink,4))(sink,frames,read==0?2u:0u),"ReleaseBuffer render");
    }

    public void Dispose()
    {
        stop.Set();
        worker?.Join();
        stop.Dispose();
    }
}
