using System.Collections;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;

internal static class Wire
{
    internal static Dictionary<string, object?> Object((string Key, object? Value)[] fields)
    {
        var values = new Dictionary<string, object?>(fields.Length, StringComparer.Ordinal);
        foreach (var (key, value) in fields) values.Add(key, value);
        return values;
    }

    internal static string Encode(object? value)
    {
        using var stream = new MemoryStream();
        using (var w = new Utf8JsonWriter(stream)) Write(w, value);
        return Encoding.UTF8.GetString(stream.GetBuffer().AsSpan(0, (int)stream.Length));
    }

    static void Write(Utf8JsonWriter w, object? value)
    {
        switch (value)
        {
            case null: w.WriteNullValue(); break;
            case string s: w.WriteStringValue(s); break;
            case bool b: w.WriteBooleanValue(b); break;
            case int n: w.WriteNumberValue(n); break;
            case long l: w.WriteNumberValue(l); break;
            case double d: w.WriteNumberValue(d); break;
            case float f: w.WriteNumberValue(f); break;
            case Dictionary<string, object?> dict:
                w.WriteStartObject();
                foreach (var (k, v) in dict) { w.WritePropertyName(k); Write(w, v); }
                w.WriteEndObject();
                break;
            case IEnumerable seq:
                w.WriteStartArray();
                foreach (var item in seq) Write(w, item);
                w.WriteEndArray();
                break;
            default: throw new InvalidOperationException("Unsupported wire value.");
        }
    }
}

internal readonly record struct BufferProfile(string Id, long WasapiDurationHns, int TargetFrames, int TrimFrames)
{
    internal static readonly BufferProfile Low = new("low", 200_000, 1440, 3360);          // ~20 ms WASAPI, ~30 ms target, ~70 ms trim
    internal static readonly BufferProfile Balanced = new("balanced", 300_000, 2400, 5280); // ~30 ms WASAPI, ~50 ms target, ~110 ms trim
    internal static readonly BufferProfile Stable = new("stable", 450_000, 3840, 8160);     // ~45 ms WASAPI, ~80 ms target, ~170 ms trim

    internal static BufferProfile Parse(string? id) => id switch
    {
        "low" => Low,
        "stable" => Stable,
        _ => Balanced
    };
}

// Thread-safe zero-allocation stereo float32 ring buffer (48 kHz, 2 ch).
internal sealed class FloatRing
{
    internal const int CapacityFrames = 16384; // ~341 ms at 48 kHz, power of 2
    const int Mask = CapacityFrames - 1;
    const int RampFrames = 240; // 5 ms click-free gain ramp at 48 kHz

    readonly object gate = new();
    readonly float[] buffer = new float[CapacityFrames * 2];
    readonly int targetFrames;
    readonly int trimFrames;
    long readPos;
    long writePos;
    long overflows;
    long underruns;
    bool receivedAny;
    float lastPeak;

    internal FloatRing(BufferProfile profile)
    {
        targetFrames = Math.Clamp(profile.TargetFrames, 480, CapacityFrames / 2);
        trimFrames = Math.Clamp(profile.TrimFrames, targetFrames + 480, CapacityFrames - 480);
    }

    internal double BufferedMs
    {
        get
        {
            lock (gate) return Math.Clamp(writePos - readPos, 0, CapacityFrames) / 48.0;
        }
    }

    internal long Overflows => Interlocked.Read(ref overflows);
    internal long Underruns => Interlocked.Read(ref underruns);
    internal float Peak => Volatile.Read(ref lastPeak);

    internal void Write(ReadOnlySpan<float> stereoSamples)
    {
        int frames = stereoSamples.Length / 2;
        if (frames <= 0) return;

        lock (gate)
        {
            if (frames > trimFrames)
            {
                stereoSamples = stereoSamples.Slice((frames - targetFrames) * 2);
                frames = targetFrames;
                Interlocked.Increment(ref overflows);
            }

            long buffered = writePos - readPos;
            if (buffered + frames > trimFrames)
            {
                long keep = Math.Max(0, targetFrames - frames);
                long drop = buffered - keep;
                if (drop > 0)
                {
                    readPos += drop;
                    Interlocked.Increment(ref overflows);
                }
            }

            int start = (int)writePos & Mask;
            int first = Math.Min(frames, CapacityFrames - start);
            int second = frames - first;
            stereoSamples[..(first * 2)].CopyTo(buffer.AsSpan(start * 2, first * 2));
            if (second > 0)
                stereoSamples.Slice(first * 2, second * 2).CopyTo(buffer.AsSpan(0, second * 2));

            writePos += frames;
            receivedAny = true;
        }
    }

    internal bool Read(Span<float> dstStereo, float targetGain, ref float currentGain)
    {
        int neededFrames = dstStereo.Length / 2;
        if (neededFrames <= 0) return false;

        bool audible = targetGain > 0.0001f || currentGain > 0.0001f;
        float peak = 0f;

        lock (gate)
        {
            long availLong = writePos - readPos;
            if (availLong <= 0)
            {
                if (receivedAny) Interlocked.Increment(ref underruns);
                currentGain = targetGain;
                Volatile.Write(ref lastPeak, 0f);
                return false;
            }

            int frames = (int)Math.Min(neededFrames, availLong);
            int start = (int)readPos & Mask;
            int first = Math.Min(frames, CapacityFrames - start);
            int second = frames - first;

            if (!audible)
            {
                currentGain = 0f;
            }
            else
            {
                CopyWithGain(buffer.AsSpan(start * 2, first * 2), dstStereo[..(first * 2)], targetGain, ref currentGain, ref peak);
                if (second > 0)
                    CopyWithGain(buffer.AsSpan(0, second * 2), dstStereo.Slice(first * 2, second * 2), targetGain, ref currentGain, ref peak);
                if (frames < neededFrames)
                {
                    dstStereo.Slice(frames * 2).Clear();
                    if (receivedAny) Interlocked.Increment(ref underruns);
                }
            }

            readPos += frames;
        }

        Volatile.Write(ref lastPeak, peak);
        return audible;
    }

    static void CopyWithGain(ReadOnlySpan<float> src, Span<float> dst, float targetGain, ref float currentGain, ref float peak)
    {
        int samples = src.Length;
        int frames = samples / 2;
        float localPeak = peak;

        if (MathF.Abs(targetGain - currentGain) < 0.0005f)
        {
            currentGain = targetGain;
            int i = 0;
            if (Vector.IsHardwareAccelerated && samples >= Vector<float>.Count)
            {
                var vGain = new Vector<float>(currentGain);
                var vMin = new Vector<float>(-1f);
                var vMax = new Vector<float>(1f);
                var vPeak = Vector<float>.Zero;
                int limit = samples - Vector<float>.Count;
                for (; i <= limit; i += Vector<float>.Count)
                {
                    var v = new Vector<float>(src.Slice(i)) * vGain;
                    v = Vector.Min(Vector.Max(v, vMin), vMax);
                    v.CopyTo(dst.Slice(i));
                    vPeak = Vector.Max(vPeak, Vector.Abs(v));
                }
                for (int k = 0; k < Vector<float>.Count; k++)
                    if (vPeak[k] > localPeak) localPeak = vPeak[k];
            }
            for (; i < samples; i++)
            {
                float s = Math.Clamp(src[i] * currentGain, -1f, 1f);
                dst[i] = s;
                float a = MathF.Abs(s);
                if (a > localPeak) localPeak = a;
            }
        }
        else
        {
            float step = (targetGain - currentGain) / RampFrames;
            for (int f = 0; f < frames; f++)
            {
                float next = currentGain + step;
                currentGain = (step > 0 ? next >= targetGain : next <= targetGain) ? targetGain : next;
                int idx = f * 2;
                float l = Math.Clamp(src[idx] * currentGain, -1f, 1f);
                float r = Math.Clamp(src[idx + 1] * currentGain, -1f, 1f);
                dst[idx] = l;
                dst[idx + 1] = r;
                float a = MathF.Max(MathF.Abs(l), MathF.Abs(r));
                if (a > localPeak) localPeak = a;
            }
        }

        peak = localPeak;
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
    internal static readonly Guid IUnknownId = new("00000000-0000-0000-C000-000000000046");
    internal static readonly Guid NotificationClientId = new("7991EEC9-7E89-4D85-8390-6C703CEC60C0");

    internal const string SystemDefaultRenderId = "@@SYSTEM_DEFAULT@@";
    internal const int AudclntDeviceInvalidated = unchecked((int)0x88890004);
    internal const int AudclntDeviceInUse = unchecked((int)0x8889000A);

    [DllImport("ole32.dll")] static extern int CoInitializeEx(nint reserved, uint mode);
    [DllImport("ole32.dll")] static extern void CoUninitialize();
    [DllImport("ole32.dll")] static extern int CoCreateInstance(Guid* cls, nint outer, uint context, Guid* iid, nint* obj);
    [DllImport("ole32.dll")] static extern void CoTaskMemFree(nint p);
    [DllImport("ole32.dll")] static extern int PropVariantClear(PropVariant* p);

    [StructLayout(LayoutKind.Sequential)] internal struct PropertyKey { internal Guid Id; internal uint Pid; }
    [StructLayout(LayoutKind.Explicit, Size = 24)] struct PropVariant
    {
        [FieldOffset(0)] internal ushort Type;
        [FieldOffset(8)] internal nint Ptr;
    }

    internal readonly struct Apartment : IDisposable
    {
        readonly bool uninitialize;
        public Apartment()
        {
            int hr = CoInitializeEx(0, 0); // COINIT_MULTITHREADED
            if (hr != unchecked((int)0x80010106)) Check(hr, "CoInitializeEx");
            uninitialize = hr >= 0;
        }
        public void Dispose() { if (uninitialize) CoUninitialize(); }
    }

    internal static void Check(int hr, string action)
    {
        if (hr < 0) throw new COMException($"{action} (0x{hr:X8})", hr);
    }

    internal static nint Method(nint p, int i) => (*(nint**)p)[i];
    internal static void Release(nint p)
    {
        if (p != 0) ((delegate* unmanaged[Stdcall]<nint, uint>)Method(p, 2))(p);
    }

    internal static nint Enumerator()
    {
        Guid cls = EnumeratorClass, iid = EnumeratorId;
        nint p = 0;
        Check(CoCreateInstance(&cls, 0, 1, &iid, &p), "MMDeviceEnumerator");
        return p;
    }

    internal static nint GetDevice(nint e, string id)
    {
        nint p = 0;
        fixed (char* chars = id) Check(((delegate* unmanaged[Stdcall]<nint, char*, nint*, int>)Method(e, 5))(e, chars, &p), "GetDevice");
        return p;
    }

    static bool IsRender(nint p)
    {
        Guid iid = EndpointId;
        nint ep = 0; int flow = -1;
        Check(((delegate* unmanaged[Stdcall]<nint, Guid*, nint*, int>)Method(p, 0))(p, &iid, &ep), "IMMEndpoint");
        try
        {
            Check(((delegate* unmanaged[Stdcall]<nint, int*, int>)Method(ep, 3))(ep, &flow), "GetDataFlow");
            return flow == 0;
        }
        finally { Release(ep); }
    }

    static bool Active(nint p)
    {
        uint state = 0;
        Check(((delegate* unmanaged[Stdcall]<nint, uint*, int>)Method(p, 6))(p, &state), "GetState");
        return state == 1;
    }

    static string Id(nint p)
    {
        nint name = 0;
        Check(((delegate* unmanaged[Stdcall]<nint, nint*, int>)Method(p, 5))(p, &name), "GetId");
        try { return Marshal.PtrToStringUni(name) ?? ""; }
        finally { CoTaskMemFree(name); }
    }

    static string Name(nint p)
    {
        nint store = 0;
        Check(((delegate* unmanaged[Stdcall]<nint, uint, nint*, int>)Method(p, 4))(p, 0, &store), "OpenPropertyStore");
        PropertyKey key = new() { Id = FriendlyNameKey, Pid = 14 };
        PropVariant v = default;
        try
        {
            Check(((delegate* unmanaged[Stdcall]<nint, PropertyKey*, PropVariant*, int>)Method(store, 5))(store, &key, &v), "GetValue");
            return v.Type == 31 ? Marshal.PtrToStringUni(v.Ptr) ?? Id(p) : Id(p);
        }
        finally { _ = PropVariantClear(&v); Release(store); }
    }

    internal static bool IsActive(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) return false;
        try
        {
            using var com = new Apartment();
            nint e = Enumerator(), p = 0;
            try { p = GetDevice(e, id); return Active(p) && IsRender(p); }
            finally { Release(p); Release(e); }
        }
        catch { return false; }
    }

    internal static (bool Active, string Name) Describe(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) return (false, "");
        try
        {
            using var com = new Apartment();
            nint e = Enumerator(), p = 0;
            try { p = GetDevice(e, id); return (Active(p) && IsRender(p), Name(p)); }
            finally { Release(p); Release(e); }
        }
        catch { return (false, ""); }
    }

    // Resolves Windows default playback endpoint (Multimedia first, Console fallback).
    internal static (string Id, string Name)? GetDefaultRender()
    {
        try
        {
            using var com = new Apartment();
            nint e = Enumerator(), p = 0;
            try
            {
                int hr = ((delegate* unmanaged[Stdcall]<nint, int, int, nint*, int>)Method(e, 4))(e, 0, 1, &p);
                if (hr < 0 || p == 0)
                {
                    p = 0;
                    hr = ((delegate* unmanaged[Stdcall]<nint, int, int, nint*, int>)Method(e, 4))(e, 0, 0, &p);
                }
                if (hr < 0 || p == 0 || !Active(p)) return null;
                return (Id(p), Name(p));
            }
            finally { Release(p); Release(e); }
        }
        catch { return null; }
    }
}

// Event-driven CoreAudio IMMNotificationClient using a Native-AOT-safe static COM vtable.
// Eliminates periodic COM polling timers: zero idle CPU wakeups, instant hot-plug & default-device notifications.
internal sealed unsafe class DeviceWatcher : IDisposable
{
    [StructLayout(LayoutKind.Sequential)]
    struct ComObject
    {
        internal nint* Vtbl;
        internal int RefCount;
        internal nint StateHandle;
    }

    static readonly nint* SharedVtbl = BuildVtbl();
    readonly Action onChange;
    nint enumerator;
    ComObject* client;
    GCHandle handle;
    bool registered;
    bool disposed;

    internal DeviceWatcher(Action onDeviceChanged)
    {
        onChange = onDeviceChanged;
        try
        {
            // Process MTA is kept alive in Program.Main for the watcher's entire lifetime.
            enumerator = CoreAudio.Enumerator();
            handle = GCHandle.Alloc(this);
            client = (ComObject*)NativeMemory.AllocZeroed((nuint)sizeof(ComObject));
            client->Vtbl = SharedVtbl;
            client->RefCount = 1;
            client->StateHandle = GCHandle.ToIntPtr(handle);
            int hr = ((delegate* unmanaged[Stdcall]<nint, nint, int>)CoreAudio.Method(enumerator, 6))(enumerator, (nint)client);
            if (hr >= 0) registered = true;
            else CleanupFailed();
        }
        catch
        {
            CleanupFailed();
        }
    }

    void CleanupFailed()
    {
        if (enumerator != 0) { CoreAudio.Release(enumerator); enumerator = 0; }
        if (client != null) { NativeMemory.Free(client); client = null; }
        if (handle.IsAllocated) handle.Free();
    }

    static nint* BuildVtbl()
    {
        nint* v = (nint*)NativeMemory.Alloc((nuint)(8 * sizeof(nint)));
        v[0] = (nint)(delegate* unmanaged[Stdcall]<ComObject*, Guid*, nint*, int>)&QueryInterface;
        v[1] = (nint)(delegate* unmanaged[Stdcall]<ComObject*, uint>)&AddRef;
        v[2] = (nint)(delegate* unmanaged[Stdcall]<ComObject*, uint>)&Release;
        v[3] = (nint)(delegate* unmanaged[Stdcall]<ComObject*, char*, uint, int>)&OnDeviceStateChanged;
        v[4] = (nint)(delegate* unmanaged[Stdcall]<ComObject*, char*, int>)&OnDeviceAdded;
        v[5] = (nint)(delegate* unmanaged[Stdcall]<ComObject*, char*, int>)&OnDeviceRemoved;
        v[6] = (nint)(delegate* unmanaged[Stdcall]<ComObject*, int, int, char*, int>)&OnDefaultDeviceChanged;
        v[7] = (nint)(delegate* unmanaged[Stdcall]<ComObject*, char*, CoreAudio.PropertyKey, int>)&OnPropertyValueChanged;
        return v;
    }

    static void Notify(ComObject* self)
    {
        nint ptr = Volatile.Read(ref self->StateHandle);
        if (ptr == 0) return;
        try
        {
            if (GCHandle.FromIntPtr(ptr).Target is DeviceWatcher w && !w.disposed)
                w.onChange();
        }
        catch { }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    static int QueryInterface(ComObject* self, Guid* riid, nint* ppv)
    {
        if (ppv == null) return unchecked((int)0x80004003);
        if (*riid == CoreAudio.IUnknownId || *riid == CoreAudio.NotificationClientId)
        {
            *ppv = (nint)self;
            Interlocked.Increment(ref self->RefCount);
            return 0;
        }
        *ppv = 0;
        return unchecked((int)0x80004002);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    static uint AddRef(ComObject* self) => (uint)Interlocked.Increment(ref self->RefCount);

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    static uint Release(ComObject* self)
    {
        int next = Interlocked.Decrement(ref self->RefCount);
        if (next == 0) NativeMemory.Free(self);
        return (uint)Math.Max(0, next);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    static int OnDeviceStateChanged(ComObject* self, char* deviceId, uint newState) { Notify(self); return 0; }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    static int OnDeviceAdded(ComObject* self, char* deviceId) { Notify(self); return 0; }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    static int OnDeviceRemoved(ComObject* self, char* deviceId) { Notify(self); return 0; }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    static int OnDefaultDeviceChanged(ComObject* self, int flow, int role, char* defaultDeviceId)
    {
        if (flow == 0 /* eRender */) Notify(self);
        return 0;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    static int OnPropertyValueChanged(ComObject* self, char* deviceId, CoreAudio.PropertyKey key) => 0;

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        try
        {
            if (registered && enumerator != 0 && client != null)
            {
                _ = ((delegate* unmanaged[Stdcall]<nint, nint, int>)CoreAudio.Method(enumerator, 7))(enumerator, (nint)client);
                registered = false;
            }
            if (enumerator != 0)
            {
                CoreAudio.Release(enumerator);
                enumerator = 0;
            }
        }
        catch { }

        if (client != null)
        {
            Volatile.Write(ref client->StateHandle, 0);
            int remaining = Interlocked.Decrement(ref client->RefCount);
            if (remaining == 0) NativeMemory.Free(client);
            client = null;
        }
        if (handle.IsAllocated) handle.Free();
    }
}

internal sealed unsafe class NativeOutput(string endpoint, FloatRing ring, BufferProfile profile, Func<float> gainProvider, Action<Exception> fault) : IDisposable
{
    [StructLayout(LayoutKind.Sequential, Pack = 2)]
    struct Format
    {
        internal ushort Tag, Channels;
        internal uint Rate, AvgBytes;
        internal ushort Align, Bits, Extra;
    }

    readonly ManualResetEvent stop = new(false);
    readonly TaskCompletionSource initialized = new(TaskCreationOptions.RunContinuationsAsynchronously);
    Thread? worker;

    internal void Start()
    {
        worker = new Thread(() =>
        {
            try { Render(); }
            catch (Exception ex) { if (!initialized.TrySetException(ex) && !stop.WaitOne(0)) fault(ex); }
        })
        {
            IsBackground = true,
            Priority = ThreadPriority.AboveNormal,
            Name = "EndpointMirror WASAPI"
        };
        worker.Start();
        initialized.Task.WaitAsync(TimeSpan.FromSeconds(4)).GetAwaiter().GetResult();
    }

    void Render()
    {
        using var ready = new AutoResetEvent(false);
        using var com = new CoreAudio.Apartment();
        nint e = 0, device = 0, client = 0, sink = 0;
        bool started = false;
        float currentGain = gainProvider();
        try
        {
            e = CoreAudio.Enumerator();
            device = CoreAudio.GetDevice(e, endpoint);
            Guid iid = CoreAudio.ClientId;
            CoreAudio.Check(((delegate* unmanaged[Stdcall]<nint, Guid*, uint, nint, nint*, int>)CoreAudio.Method(device, 3))(device, &iid, 1, 0, &client), "Activate IAudioClient");
            Format f = new() { Tag = 3, Channels = 2, Rate = 48000, AvgBytes = 384000, Align = 8, Bits = 32 };
            const uint eventCallback = 0x00040000, autoConvertPcm = 0x80000000, quality = 0x08000000;
            CoreAudio.Check(((delegate* unmanaged[Stdcall]<nint, int, uint, long, long, Format*, Guid*, int>)CoreAudio.Method(client, 3))(client, 0, eventCallback | autoConvertPcm | quality, profile.WasapiDurationHns, 0, &f, null), "Initialize shared PCM");
            CoreAudio.Check(((delegate* unmanaged[Stdcall]<nint, nint, int>)CoreAudio.Method(client, 13))(client, ready.SafeWaitHandle.DangerousGetHandle()), "SetEventHandle");
            uint frames = 0;
            CoreAudio.Check(((delegate* unmanaged[Stdcall]<nint, uint*, int>)CoreAudio.Method(client, 4))(client, &frames), "GetBufferSize");
            if (frames == 0 || frames > 480000) throw new IOException("Unexpected WASAPI buffer size.");
            iid = CoreAudio.RenderId;
            CoreAudio.Check(((delegate* unmanaged[Stdcall]<nint, Guid*, nint*, int>)CoreAudio.Method(client, 14))(client, &iid, &sink), "GetService render");
            Fill(sink, frames, prime: true, ref currentGain);
            CoreAudio.Check(((delegate* unmanaged[Stdcall]<nint, int>)CoreAudio.Method(client, 10))(client), "Start WASAPI");
            started = true;
            initialized.TrySetResult();
            WaitHandle[] handles = [stop, ready];
            while (true)
            {
                int signal = WaitHandle.WaitAny(handles, 2000);
                if (signal == 0) return;
                if (signal == WaitHandle.WaitTimeout) throw new IOException("WASAPI render event timed out.");
                uint padding = 0;
                CoreAudio.Check(((delegate* unmanaged[Stdcall]<nint, uint*, int>)CoreAudio.Method(client, 6))(client, &padding), "GetCurrentPadding");
                if (padding > frames) throw new IOException("Invalid WASAPI padding.");
                if (padding < frames) Fill(sink, frames - padding, prime: false, ref currentGain);
            }
        }
        catch (Exception ex)
        {
            if (!initialized.TrySetException(ex) && !stop.WaitOne(0)) fault(ex);
        }
        finally
        {
            if (started) _ = ((delegate* unmanaged[Stdcall]<nint, int>)CoreAudio.Method(client, 11))(client);
            CoreAudio.Release(sink);
            CoreAudio.Release(client);
            CoreAudio.Release(device);
            CoreAudio.Release(e);
        }
    }

    void Fill(nint sink, uint frames, bool prime, ref float currentGain)
    {
        int count = checked((int)frames);
        byte* target = null;
        CoreAudio.Check(((delegate* unmanaged[Stdcall]<nint, uint, byte**, int>)CoreAudio.Method(sink, 3))(sink, frames, &target), "GetBuffer render");
        bool audible = !prime && ring.Read(new Span<float>(target, checked(count * 2)), gainProvider(), ref currentGain);
        CoreAudio.Check(((delegate* unmanaged[Stdcall]<nint, uint, uint, int>)CoreAudio.Method(sink, 4))(sink, frames, audible ? 0u : 2u), "ReleaseBuffer render");
    }

    public void Dispose()
    {
        stop.Set();
        worker?.Join(400);
        stop.Dispose();
    }
}
