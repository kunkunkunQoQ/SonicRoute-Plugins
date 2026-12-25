using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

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

    static string ReadId(nint p)
    {
        nint name = 0;
        Check(((delegate* unmanaged[Stdcall]<nint, nint*, int>)Method(p, 5))(p, &name), "GetId");
        try { return Marshal.PtrToStringUni(name) ?? ""; }
        finally { CoTaskMemFree(name); }
    }

    static string ReadName(nint p)
    {
        nint store = 0;
        Check(((delegate* unmanaged[Stdcall]<nint, uint, nint*, int>)Method(p, 4))(p, 0, &store), "OpenPropertyStore");
        PropertyKey key = new() { Id = FriendlyNameKey, Pid = 14 };
        PropVariant v = default;
        try
        {
            Check(((delegate* unmanaged[Stdcall]<nint, PropertyKey*, PropVariant*, int>)Method(store, 5))(store, &key, &v), "GetValue");
            return v.Type == 31 ? Marshal.PtrToStringUni(v.Ptr) ?? ReadId(p) : ReadId(p);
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
            try { p = GetDevice(e, id); return (Active(p) && IsRender(p), ReadName(p)); }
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
                // IMMDeviceEnumerator::GetDefaultAudioEndpoint (vtable slot 4): flow=0 (eRender), role=1 (eMultimedia)
                int hr = ((delegate* unmanaged[Stdcall]<nint, int, int, nint*, int>)Method(e, 4))(e, 0, 1, &p);
                if (hr < 0 || p == 0)
                {
                    p = 0;
                    hr = ((delegate* unmanaged[Stdcall]<nint, int, int, nint*, int>)Method(e, 4))(e, 0, 0, &p);
                }
                if (hr < 0 || p == 0) return null;
                if (!Active(p)) return null;
                return (ReadId(p), ReadName(p));
            }
            finally { Release(p); Release(e); }
        }
        catch { return null; }
    }
}

// Event-driven CoreAudio IMMNotificationClient using a Native-AOT-safe static COM vtable.
// Zero polling threads, zero idle CPU wakeups.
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
            // Keep process MTA alive for the watcher's lifetime (initialized in Program.Main);
            // never call CoUninitialize() here while holding a live IMMDeviceEnumerator pointer!
            enumerator = CoreAudio.Enumerator();
            handle = GCHandle.Alloc(this);
            client = (ComObject*)NativeMemory.AllocZeroed((nuint)sizeof(ComObject));
            client->Vtbl = SharedVtbl;
            client->RefCount = 1;
            client->StateHandle = GCHandle.ToIntPtr(handle);
            // IMMDeviceEnumerator::RegisterEndpointNotificationCallback (vtable slot 6)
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
        return unchecked((int)0x80004002); // E_NOINTERFACE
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
                // IMMDeviceEnumerator::UnregisterEndpointNotificationCallback (vtable slot 7)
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

internal static unsafe class NativeShell
{
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern nint ILCreateFromPathW(string pszPath);

    [DllImport("shell32.dll")]
    static extern int SHOpenFolderAndSelectItems(nint pidlFolder, uint cidl, nint apidl, uint dwFlags);

    [DllImport("shell32.dll")]
    static extern void ILFree(nint pidl);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern nint ShellExecuteW(nint hwnd, string lpOperation, string lpFile, string? lpParameters, string? lpDirectory, int nShowCmd);

    [DllImport("ole32.dll")]
    static extern int CoInitializeEx(nint reserved, uint mode);

    [DllImport("ole32.dll")]
    static extern void CoUninitialize();

    internal static bool RevealFile(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath)) return false;
        string full = Path.GetFullPath(filePath);
        // SHOpenFolderAndSelectItems requires STA; run on a dedicated STA thread so it never hits RPC_E_CHANGED_MODE on MTA threads.
        bool ok = false;
        var sta = new Thread(() =>
        {
            int hrInit = CoInitializeEx(0, 2); // COINIT_APARTMENTTHREADED
            bool uninit = hrInit >= 0;
            nint pidl = 0;
            try
            {
                pidl = ILCreateFromPathW(full);
                if (pidl != 0 && SHOpenFolderAndSelectItems(pidl, 0, 0, 0) >= 0)
                    ok = true;
            }
            catch { }
            finally
            {
                if (pidl != 0) ILFree(pidl);
                if (uninit) CoUninitialize();
            }
        })
        {
            IsBackground = true,
            Name = "AudioReplay ShellReveal"
        };
        sta.SetApartmentState(ApartmentState.STA);
        sta.Start();
        sta.Join(1200);
        return ok || OpenFolder(Path.GetDirectoryName(full) ?? "");
    }

    internal static bool OpenFolder(string folderPath)
    {
        if (string.IsNullOrWhiteSpace(folderPath) || !Directory.Exists(folderPath)) return false;
        string full = Path.GetFullPath(folderPath);
        return ShellExecuteW(0, "open", full, null, null, 1 /* SW_SHOWNORMAL */) > 32;
    }
}

// On-demand WASAPI shared-mode preview player for saved 16-bit PCM WAV clips.
// Zero threads exist when not actively previewing.
internal sealed unsafe class WavPreviewPlayer : IDisposable
{
    [StructLayout(LayoutKind.Sequential, Pack = 2)]
    struct WaveFormat
    {
        internal ushort Tag, Channels;
        internal uint Rate, AvgBytes;
        internal ushort Align, Bits, Extra;
    }

    readonly object gate = new();
    ManualResetEvent? stop;
    Thread? worker;
    string? currentId;

    internal string? PlayingClipId
    {
        get { lock (gate) return currentId; }
    }

    internal bool IsPlaying => PlayingClipId != null;

    internal bool Start(string clipId, string filePath, Action onStopped, Action<string> onError)
    {
        Stop();
        if (!File.Exists(filePath)) return false;

        int channels, sampleRate, dataOffset, dataLength;
        try
        {
            if (!TryParseWavHeader(filePath, out channels, out sampleRate, out dataOffset, out dataLength))
                return false;
        }
        catch { return false; }

        var localStop = new ManualResetEvent(false);
        lock (gate)
        {
            stop = localStop;
            currentId = clipId;
        }

        var thread = new Thread(() =>
        {
            try
            {
                PlayLoop(filePath, channels, sampleRate, dataOffset, dataLength, localStop);
            }
            catch (Exception ex)
            {
                if (!localStop.WaitOne(0)) onError(ex.Message);
            }
            finally
            {
                bool notify = false;
                lock (gate)
                {
                    if (ReferenceEquals(stop, localStop))
                    {
                        stop = null;
                        currentId = null;
                        worker = null;
                        notify = true;
                    }
                }
                localStop.Dispose();
                if (notify) onStopped();
            }
        })
        {
            IsBackground = true,
            Name = "AudioReplay Preview"
        };

        lock (gate) worker = thread;
        thread.Start();
        return true;
    }

    internal void Stop()
    {
        ManualResetEvent? s;
        Thread? w;
        lock (gate)
        {
            s = stop;
            w = worker;
            stop = null;
            worker = null;
            currentId = null;
        }
        if (s != null)
        {
            try { s.Set(); } catch (ObjectDisposedException) { }
            w?.Join(350);
        }
    }

    static bool TryParseWavHeader(string path, out int channels, out int sampleRate, out int dataOffset, out int dataLength)
    {
        channels = sampleRate = dataOffset = dataLength = 0;
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (fs.Length < 44) return false;
        Span<byte> hdr = stackalloc byte[12];
        fs.ReadExactly(hdr);
        if (hdr[0] != 'R' || hdr[1] != 'I' || hdr[2] != 'F' || hdr[3] != 'F' ||
            hdr[8] != 'W' || hdr[9] != 'A' || hdr[10] != 'V' || hdr[11] != 'E') return false;

        bool gotFmt = false;
        Span<byte> chunk = stackalloc byte[8];
        Span<byte> fmt = stackalloc byte[16];
        while (fs.Position + 8 <= fs.Length)
        {
            fs.ReadExactly(chunk);
            uint size = BitConverter.ToUInt32(chunk[4..8]);
            long nextPos = fs.Position + size + (size & 1);
            if (chunk[0] == 'f' && chunk[1] == 'm' && chunk[2] == 't' && chunk[3] == ' ')
            {
                if (size < 16 || fs.Position + 16 > fs.Length) return false;
                fs.ReadExactly(fmt);
                ushort tag = BitConverter.ToUInt16(fmt[0..2]);
                channels = BitConverter.ToUInt16(fmt[2..4]);
                sampleRate = (int)BitConverter.ToUInt32(fmt[4..8]);
                ushort bits = BitConverter.ToUInt16(fmt[14..16]);
                if (tag != 1 || bits != 16 || channels is not (1 or 2) || sampleRate is < 8000 or > 192000) return false;
                gotFmt = true;
            }
            else if (chunk[0] == 'd' && chunk[1] == 'a' && chunk[2] == 't' && chunk[3] == 'a')
            {
                dataOffset = (int)fs.Position;
                dataLength = (int)Math.Min(size, fs.Length - fs.Position);
                return gotFmt && dataLength > 0;
            }
            if (nextPos > fs.Length) break;
            fs.Position = nextPos;
        }
        return false;
    }

    static void PlayLoop(string path, int channels, int sampleRate, int dataOffset, int dataLength, ManualResetEvent stopEvt)
    {
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        fs.Position = dataOffset;

        using var ready = new AutoResetEvent(false);
        using var com = new CoreAudio.Apartment();
        nint e = 0, dev = 0, client = 0, sink = 0;
        bool started = false;
        try
        {
            e = CoreAudio.Enumerator();
            int hr = ((delegate* unmanaged[Stdcall]<nint, int, int, nint*, int>)CoreAudio.Method(e, 4))(e, 0, 1, &dev);
            if (hr < 0 || dev == 0)
                CoreAudio.Check(((delegate* unmanaged[Stdcall]<nint, int, int, nint*, int>)CoreAudio.Method(e, 4))(e, 0, 0, &dev), "GetDefaultAudioEndpoint");
            Guid iid = CoreAudio.ClientId;
            CoreAudio.Check(((delegate* unmanaged[Stdcall]<nint, Guid*, uint, nint, nint*, int>)CoreAudio.Method(dev, 3))(dev, &iid, 1, 0, &client), "Activate IAudioClient");

            int frameBytes = channels * 2;
            WaveFormat wf = new()
            {
                Tag = 1,
                Channels = (ushort)channels,
                Rate = (uint)sampleRate,
                AvgBytes = (uint)(sampleRate * frameBytes),
                Align = (ushort)frameBytes,
                Bits = 16
            };
            const uint eventCallback = 0x00040000, autoConvertPcm = 0x80000000, quality = 0x08000000;
            CoreAudio.Check(((delegate* unmanaged[Stdcall]<nint, int, uint, long, long, WaveFormat*, Guid*, int>)CoreAudio.Method(client, 3))(
                client, 0, eventCallback | autoConvertPcm | quality, 400_000, 0, &wf, null), "Initialize preview");
            CoreAudio.Check(((delegate* unmanaged[Stdcall]<nint, nint, int>)CoreAudio.Method(client, 13))(client, ready.SafeWaitHandle.DangerousGetHandle()), "SetEventHandle");
            uint bufFrames = 0;
            CoreAudio.Check(((delegate* unmanaged[Stdcall]<nint, uint*, int>)CoreAudio.Method(client, 4))(client, &bufFrames), "GetBufferSize");
            iid = CoreAudio.RenderId;
            CoreAudio.Check(((delegate* unmanaged[Stdcall]<nint, Guid*, nint*, int>)CoreAudio.Method(client, 14))(client, &iid, &sink), "GetService render");

            int remaining = dataLength;
            var ioBuf = new byte[Math.Max(4096, (int)bufFrames * frameBytes)];
            bool eof = false;

            void Pump(nint renderSink, uint frames)
            {
                if (frames == 0) return;
                byte* target = null;
                CoreAudio.Check(((delegate* unmanaged[Stdcall]<nint, uint, byte**, int>)CoreAudio.Method(renderSink, 3))(renderSink, frames, &target), "GetBuffer");
                int wantBytes = checked((int)frames * frameBytes);
                if (remaining <= 0)
                {
                    eof = true;
                    CoreAudio.Check(((delegate* unmanaged[Stdcall]<nint, uint, uint, int>)CoreAudio.Method(renderSink, 4))(renderSink, frames, 2u), "ReleaseBuffer");
                    return;
                }
                int toRead = Math.Min(wantBytes, remaining);
                if (toRead > ioBuf.Length) ioBuf = new byte[toRead];
                int got = 0;
                while (got < toRead)
                {
                    int r = fs.Read(ioBuf, got, toRead - got);
                    if (r <= 0) break;
                    got += r;
                }
                remaining -= got;
                if (got > 0) ioBuf.AsSpan(0, got).CopyTo(new Span<byte>(target, got));
                if (got < wantBytes) new Span<byte>(target + got, wantBytes - got).Clear();
                if (remaining <= 0) eof = true;
                CoreAudio.Check(((delegate* unmanaged[Stdcall]<nint, uint, uint, int>)CoreAudio.Method(renderSink, 4))(renderSink, frames, 0u), "ReleaseBuffer");
            }

            Pump(sink, bufFrames);
            CoreAudio.Check(((delegate* unmanaged[Stdcall]<nint, int>)CoreAudio.Method(client, 10))(client), "Start");
            started = true;

            WaitHandle[] waits = [stopEvt, ready];
            int drainTail = 0;
            while (true)
            {
                int w = WaitHandle.WaitAny(waits, 1500);
                if (w == 0 || w == WaitHandle.WaitTimeout) return;
                uint padding = 0;
                CoreAudio.Check(((delegate* unmanaged[Stdcall]<nint, uint*, int>)CoreAudio.Method(client, 6))(client, &padding), "GetCurrentPadding");
                if (eof)
                {
                    if (padding == 0 || ++drainTail >= 6) return;
                    if (padding < bufFrames) Pump(sink, bufFrames - padding);
                }
                else if (padding < bufFrames)
                {
                    Pump(sink, bufFrames - padding);
                }
            }
        }
        finally
        {
            if (started) _ = ((delegate* unmanaged[Stdcall]<nint, int>)CoreAudio.Method(client, 11))(client);
            CoreAudio.Release(sink);
            CoreAudio.Release(client);
            CoreAudio.Release(dev);
            CoreAudio.Release(e);
        }
    }

    public void Dispose() => Stop();
}
