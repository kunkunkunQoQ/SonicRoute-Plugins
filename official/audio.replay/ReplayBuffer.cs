using System.Diagnostics;
using System.IO.MemoryMappedFiles;
using System.Numerics;

internal static unsafe class HostRing
{
    internal const int Capacity = 8192, Header = 192, Bytes = Header + Capacity * 8;

    internal static int Drain(byte* ptr, float[] scratch, out long hostDrops, out bool hostSilent)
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
        if (frames == 0) return 0;

        float* ringBase = (float*)(ptr + Header);
        int start = (int)r & (Capacity - 1);
        int first = Math.Min(frames, Capacity - start);
        int second = frames - first;

        SanitizeCopy(new ReadOnlySpan<float>(ringBase + start * 2, first * 2), scratch.AsSpan(0, first * 2));
        if (second > 0)
            SanitizeCopy(new ReadOnlySpan<float>(ringBase, second * 2), scratch.AsSpan(first * 2, second * 2));

        Volatile.Write(ref *(long*)(ptr + 128), w);
        return frames;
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

internal static class MonoClock
{
    internal static double NowMs => Stopwatch.GetTimestamp() * 1000.0 / Stopwatch.Frequency;
}

internal readonly record struct TrackStats(
    double TimelineSeconds,
    double AudibleSeconds,
    long MemoryBytes,
    float Peak,
    long HostDrops,
    bool HasAudio);

internal sealed class TrackSnapshot(string label, double startMs, double endMs, short[] stereoPcm)
{
    internal string Label { get; } = label;
    internal double StartMs { get; } = startMs;
    internal double EndMs { get; } = endMs;
    internal short[] StereoPcm { get; } = stereoPcm;
    internal int Frames => StereoPcm.Length / 2;
}

// Sparse wall-clock-aligned stereo int16 rolling buffer (48 kHz).
// Silent gaps allocate ZERO PCM bytes so idle RAM stays near zero, while preserving exact timing
// across host audio.tap silence-skipping and device switch transitions.
internal sealed class ReplayTrack
{
    internal const int SampleRate = 48_000;
    internal const int ChunkFrames = 48_000; // 1.0 second per chunk = 192 KB when non-silent, 0 bytes when silent
    const float SilenceThreshold = 0.0005f;  // ~ -66 dBFS: below this treat packet as silent
    const short TrimThreshold = 64;          // ~ -54 dBFS: silence trim threshold on int16
    const int TrimPrePadFrames = 12_000;     // 250 ms breath margin before audio starts
    const int TrimPostPadFrames = 16_800;    // 350 ms breath margin after audio ends
    const int BoundaryFadeFrames = 240;      // 5 ms click-free edge fade
    const double GapThresholdMs = 120.0;     // Only insert virtual silence if no packets arrived for > 120 ms

    sealed class Chunk
    {
        internal double StartMs;
        internal int Frames;
        internal short[]? Pcm; // null = pure silence chunk (0 heap bytes!)
        internal bool HasAudible;
        internal double EndMs => StartMs + Frames * (1000.0 / SampleRate);
    }

    readonly object gate = new();
    readonly LinkedList<Chunk> chunks = new();
    double lastSampleEndMs;
    double lastArrivalMs;
    double lastPeakAtMs;
    float lastPeak;
    long memoryBytes;
    long hostDrops;
    int maxWindowSeconds;

    internal string Key { get; }
    internal string Label { get; set; }
    internal string Kind { get; }
    internal string GroupId { get; set; }
    internal string? ActiveStreamId { get; set; }
    internal double ClosedAtMs { get; set; } // 0 = currently open/active

    internal ReplayTrack(string key, string label, string kind, string groupId, int windowSeconds)
    {
        Key = key;
        Label = label;
        Kind = kind;
        GroupId = groupId;
        maxWindowSeconds = Math.Clamp(windowSeconds, 15, 300);
    }

    internal bool IsClosed => ClosedAtMs > 0;
    internal long MemoryBytes => Interlocked.Read(ref memoryBytes);

    internal void SetWindowSeconds(int seconds)
    {
        lock (gate)
        {
            maxWindowSeconds = Math.Clamp(seconds, 15, 300);
            PruneLocked(MonoClock.NowMs);
        }
    }

    internal void SetHostDrops(long drops) => Interlocked.Exchange(ref hostDrops, drops);

    internal void AppendPcm(ReadOnlySpan<float> stereoFloats, int frames, bool hostMarkedSilent, double nowMs)
    {
        if (frames <= 0) return;

        float peak = 0f;
        if (!hostMarkedSilent)
        {
            int samples = frames * 2;
            for (int i = 0; i < samples; i++)
            {
                float a = MathF.Abs(stereoFloats[i]);
                if (a > peak) peak = a;
            }
        }
        bool silent = hostMarkedSilent || peak < SilenceThreshold;

        lock (gate)
        {
            double packetMs = frames * (1000.0 / SampleRate);
            if (lastSampleEndMs <= 0)
            {
                lastSampleEndMs = nowMs - packetMs;
            }
            else if (nowMs - lastArrivalMs > GapThresholdMs)
            {
                double gapMs = nowMs - packetMs - lastSampleEndMs;
                if (gapMs > 15.0)
                {
                    double clampedGapMs = Math.Min(gapMs, maxWindowSeconds * 1000.0);
                    double gapStart = nowMs - packetMs - clampedGapMs;
                    if (gapMs > maxWindowSeconds * 1000.0)
                    {
                        ClearChunksLocked();
                        lastSampleEndMs = gapStart;
                    }
                    int gapFrames = (int)Math.Round(clampedGapMs * (SampleRate / 1000.0));
                    AppendSilentFramesLocked(gapFrames, lastSampleEndMs);
                    lastSampleEndMs = nowMs - packetMs;
                }
            }

            if (silent)
            {
                AppendSilentFramesLocked(frames, lastSampleEndMs);
            }
            else
            {
                AppendAudioFramesLocked(stereoFloats, frames, lastSampleEndMs);
            }

            lastSampleEndMs += packetMs;
            lastArrivalMs = nowMs;
            if (peak > 0f)
            {
                lastPeak = peak;
                lastPeakAtMs = nowMs;
            }
            else if (nowMs - lastPeakAtMs > 180.0)
            {
                lastPeak = 0f;
            }

            PruneLocked(Math.Max(nowMs, lastSampleEndMs));
        }
    }

    void AppendSilentFramesLocked(int frames, double startMs)
    {
        double cursorMs = startMs;
        int remaining = frames;
        while (remaining > 0)
        {
            var tail = chunks.Last?.Value;
            if (tail != null && tail.Pcm == null && tail.Frames < ChunkFrames)
            {
                int take = Math.Min(remaining, ChunkFrames - tail.Frames);
                tail.Frames += take;
                cursorMs += take * (1000.0 / SampleRate);
                remaining -= take;
                continue;
            }
            int alloc = Math.Min(remaining, ChunkFrames);
            chunks.AddLast(new Chunk { StartMs = cursorMs, Frames = alloc, Pcm = null, HasAudible = false });
            cursorMs += alloc * (1000.0 / SampleRate);
            remaining -= alloc;
        }
    }

    void AppendAudioFramesLocked(ReadOnlySpan<float> stereoFloats, int frames, double startMs)
    {
        int srcFrame = 0;
        double cursorMs = startMs;
        while (srcFrame < frames)
        {
            var tail = chunks.Last?.Value;
            if (tail == null || tail.Pcm == null || tail.Frames >= ChunkFrames)
            {
                tail = new Chunk
                {
                    StartMs = cursorMs,
                    Frames = 0,
                    Pcm = new short[ChunkFrames * 2],
                    HasAudible = true
                };
                chunks.AddLast(tail);
                Interlocked.Add(ref memoryBytes, tail.Pcm.Length * sizeof(short));
            }

            int take = Math.Min(frames - srcFrame, ChunkFrames - tail.Frames);
            ConvertFloatToInt16(
                stereoFloats.Slice(srcFrame * 2, take * 2),
                tail.Pcm.AsSpan(tail.Frames * 2, take * 2));
            tail.Frames += take;
            tail.HasAudible = true;
            srcFrame += take;
            cursorMs += take * (1000.0 / SampleRate);
        }
    }

    static void ConvertFloatToInt16(ReadOnlySpan<float> src, Span<short> dst)
    {
        for (int i = 0; i < src.Length; i++)
        {
            float s = Math.Clamp(src[i], -1f, 1f);
            dst[i] = (short)Math.Clamp((int)MathF.Round(s * 32767f), -32767, 32767);
        }
    }

    internal void Prune(double nowMs)
    {
        lock (gate) PruneLocked(Math.Max(nowMs, lastSampleEndMs));
    }

    void PruneLocked(double referenceEndMs)
    {
        // Keep a small 2s guard margin above maxWindowSeconds so boundary saves never lose a fraction.
        double cutoffMs = referenceEndMs - (maxWindowSeconds + 2) * 1000.0;
        while (chunks.First is { } node && node.Value.EndMs < cutoffMs)
        {
            var c = node.Value;
            chunks.RemoveFirst();
            if (c.Pcm != null)
            {
                Array.Clear(c.Pcm);
                Interlocked.Add(ref memoryBytes, -c.Pcm.Length * sizeof(short));
            }
        }
    }

    internal void Clear()
    {
        lock (gate)
        {
            ClearChunksLocked();
            lastSampleEndMs = 0;
            lastArrivalMs = 0;
            lastPeak = 0;
            lastPeakAtMs = 0;
        }
    }

    void ClearChunksLocked()
    {
        foreach (var c in chunks)
        {
            if (c.Pcm != null)
            {
                Array.Clear(c.Pcm);
                Interlocked.Add(ref memoryBytes, -c.Pcm.Length * sizeof(short));
            }
        }
        chunks.Clear();
    }

    internal TrackStats GetStats(double nowMs)
    {
        lock (gate)
        {
            double refEnd = IsClosed ? Math.Max(ClosedAtMs, lastSampleEndMs) : Math.Max(nowMs, lastSampleEndMs);
            if (!IsClosed) PruneLocked(refEnd);

            double windowStart = refEnd - maxWindowSeconds * 1000.0;
            long audibleFrames = 0;
            double earliestStart = double.MaxValue;
            double latestEnd = 0;

            foreach (var c in chunks)
            {
                if (c.EndMs <= windowStart || c.StartMs >= refEnd) continue;
                double s = Math.Max(c.StartMs, windowStart);
                double e = Math.Min(c.EndMs, refEnd);
                if (e <= s) continue;
                if (s < earliestStart) earliestStart = s;
                if (e > latestEnd) latestEnd = e;
                if (c.HasAudible)
                    audibleFrames += (long)Math.Round((e - s) * (SampleRate / 1000.0));
            }

            float peak = (!IsClosed && nowMs - lastPeakAtMs <= 220.0) ? lastPeak : 0f;
            double timelineSec = earliestStart < latestEnd ? Math.Min(maxWindowSeconds, (latestEnd - earliestStart) / 1000.0) : 0;
            double audibleSec = Math.Min(maxWindowSeconds, audibleFrames / (double)SampleRate);
            return new TrackStats(timelineSec, audibleSec, Interlocked.Read(ref memoryBytes), peak, Interlocked.Read(ref hostDrops), audibleFrames > 0);
        }
    }

    internal double LastAudibleEndMs
    {
        get
        {
            lock (gate)
            {
                for (var n = chunks.Last; n != null; n = n.Previous)
                    if (n.Value.HasAudible) return n.Value.EndMs;
                return 0;
            }
        }
    }

    // Snapshots the requested lookback window aligned to [windowStartMs, windowEndMs].
    // Returns null if no audible PCM exists in the requested window.
    internal TrackSnapshot? SnapshotWindow(double windowStartMs, double windowEndMs)
    {
        int totalFrames = (int)Math.Clamp(Math.Round((windowEndMs - windowStartMs) * (SampleRate / 1000.0)), 0, 300 * SampleRate);
        if (totalFrames <= 0) return null;

        lock (gate)
        {
            bool anyAudible = false;
            foreach (var c in chunks)
            {
                if (c.HasAudible && c.EndMs > windowStartMs && c.StartMs < windowEndMs)
                {
                    anyAudible = true;
                    break;
                }
            }
            if (!anyAudible) return null;

            var pcm = new short[totalFrames * 2];
            foreach (var c in chunks)
            {
                if (c.Pcm == null || c.Frames <= 0) continue;
                if (c.EndMs <= windowStartMs || c.StartMs >= windowEndMs) continue;

                double overlapStart = Math.Max(c.StartMs, windowStartMs);
                double overlapEnd = Math.Min(c.EndMs, windowEndMs);
                int srcStartFrame = Math.Clamp((int)Math.Round((overlapStart - c.StartMs) * (SampleRate / 1000.0)), 0, c.Frames);
                int dstStartFrame = Math.Clamp((int)Math.Round((overlapStart - windowStartMs) * (SampleRate / 1000.0)), 0, totalFrames);
                int copyFrames = Math.Clamp((int)Math.Round((overlapEnd - overlapStart) * (SampleRate / 1000.0)), 0,
                    Math.Min(c.Frames - srcStartFrame, totalFrames - dstStartFrame));

                if (copyFrames > 0)
                    c.Pcm.AsSpan(srcStartFrame * 2, copyFrames * 2).CopyTo(pcm.AsSpan(dstStartFrame * 2, copyFrames * 2));
            }
            return new TrackSnapshot(Label, windowStartMs, windowEndMs, pcm);
        }
    }

    internal static short[]? FinalizeClip(short[] stereoPcm, bool trimSilence, bool mono)
    {
        int frames = stereoPcm.Length / 2;
        if (frames <= 0) return null;

        int firstAudible = -1, lastAudible = -1;
        for (int f = 0; f < frames; f++)
        {
            int l = Math.Abs((int)stereoPcm[f * 2]);
            int r = Math.Abs((int)stereoPcm[f * 2 + 1]);
            if (l >= TrimThreshold || r >= TrimThreshold)
            {
                if (firstAudible < 0) firstAudible = f;
                lastAudible = f;
            }
        }
        if (firstAudible < 0) return null; // Pure silence — never write an empty WAV

        int start = trimSilence ? Math.Max(0, firstAudible - TrimPrePadFrames) : 0;
        int end = trimSilence ? Math.Min(frames, lastAudible + 1 + TrimPostPadFrames) : frames;
        int outFrames = end - start;
        if (outFrames <= 0) return null;

        short[] output;
        if (mono)
        {
            output = new short[outFrames];
            for (int f = 0; f < outFrames; f++)
            {
                int idx = (start + f) * 2;
                output[f] = (short)((stereoPcm[idx] + stereoPcm[idx + 1]) / 2);
            }
            ApplyEdgeFade(output, 1);
        }
        else
        {
            output = new short[outFrames * 2];
            stereoPcm.AsSpan(start * 2, outFrames * 2).CopyTo(output);
            ApplyEdgeFade(output, 2);
        }
        return output;
    }

    static void ApplyEdgeFade(short[] pcm, int channels)
    {
        int frames = pcm.Length / channels;
        int fade = Math.Min(BoundaryFadeFrames, frames / 2);
        if (fade <= 1) return;
        for (int f = 0; f < fade; f++)
        {
            float g = f / (float)fade;
            int head = f * channels;
            int tail = (frames - 1 - f) * channels;
            for (int c = 0; c < channels; c++)
            {
                pcm[head + c] = (short)MathF.Round(pcm[head + c] * g);
                pcm[tail + c] = (short)MathF.Round(pcm[tail + c] * g);
            }
        }
    }

    // Mixes multiple wall-clock-aligned stereo snapshots with smooth soft-limiting (prevents digital clipping).
    internal static short[]? MixSnapshots(IReadOnlyList<TrackSnapshot> snapshots)
    {
        if (snapshots.Count == 0) return null;
        if (snapshots.Count == 1) return snapshots[0].StereoPcm;

        int maxSamples = snapshots.Max(s => s.StereoPcm.Length);
        var mixed = new short[maxSamples];
        for (int i = 0; i < maxSamples; i++)
        {
            float sum = 0f;
            for (int t = 0; t < snapshots.Count; t++)
            {
                var buf = snapshots[t].StereoPcm;
                if (i < buf.Length) sum += buf[i] * (1f / 32767f);
            }
            // Transparent below 0.85; smooth hyperbolic knee above 0.85 prevents harsh clipping.
            float limited = SoftLimit(sum);
            mixed[i] = (short)Math.Clamp((int)MathF.Round(limited * 32767f), -32767, 32767);
        }
        return mixed;
    }

    static float SoftLimit(float x)
    {
        float a = MathF.Abs(x);
        if (a <= 0.85f) return x;
        float excess = a - 0.85f;
        float compressed = 0.85f + 0.15f * MathF.Tanh(excess / 0.15f);
        return x < 0 ? -compressed : compressed;
    }
}

// Dedicated event-driven consumer for one SonicRoute shared-memory ring -> ReplayTrack.
// Sleeps on kernel AutoResetEvent with zero CPU wakeups while silent.
internal sealed class RingConsumer : IDisposable
{
    readonly CancellationTokenSource cancel = new();
    readonly Task worker;
    readonly Action<Exception>? onFault;
    readonly Func<bool>? suppressWrite;

    internal string StreamId { get; }
    internal ReplayTrack Track { get; }

    internal RingConsumer(string streamId, string mapName, string signalName, ReplayTrack track, Action<Exception>? fault = null, Func<bool>? suppressWrite = null)
    {
        StreamId = streamId;
        Track = track;
        onFault = fault;
        this.suppressWrite = suppressWrite;

        var map = MemoryMappedFile.OpenExisting(mapName, MemoryMappedFileRights.ReadWrite);
        EventWaitHandle? signal = null;
        MemoryMappedViewAccessor? view = null;
        try
        {
            signal = EventWaitHandle.OpenExisting(signalName);
            view = map.CreateViewAccessor(0, HostRing.Bytes, MemoryMappedFileAccess.ReadWrite);
            var ownedSignal = signal;
            var ownedView = view;
            worker = Task.Factory.StartNew(
                () => Loop(map, ownedView, ownedSignal),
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

    unsafe void Loop(MemoryMappedFile map, MemoryMappedViewAccessor view, EventWaitHandle signal)
    {
        using (map) using (view) using (signal)
        try
        {
            byte* ptr = null;
            view.SafeMemoryMappedViewHandle.AcquirePointer(ref ptr);
            try
            {
                var scratch = new float[HostRing.Capacity * 2];
                WaitHandle[] waits = [cancel.Token.WaitHandle, signal];
                while (!cancel.IsCancellationRequested)
                {
                    int frames = HostRing.Drain(ptr + view.PointerOffset, scratch, out long drops, out bool hostSilent);
                    Track.SetHostDrops(drops);
                    if (frames > 0 && suppressWrite?.Invoke() != true)
                        Track.AppendPcm(scratch.AsSpan(0, frames * 2), frames, hostSilent, MonoClock.NowMs);
                    if (WaitHandle.WaitAny(waits, 250) == 0) break;
                }
            }
            finally { view.SafeMemoryMappedViewHandle.ReleasePointer(); }
        }
        catch (Exception ex)
        {
            if (!cancel.IsCancellationRequested) onFault?.Invoke(ex);
        }
    }

    public void Dispose()
    {
        cancel.Cancel();
        try { worker.Wait(300); } catch { }
        cancel.Dispose();
    }
}
