using System.Globalization;
using System.Text;
using System.Text.Json;

internal sealed record ClipRecord(
    string Id,
    string FileName,
    string FullPath,
    string SourceLabel,
    double DurationSec,
    long SizeBytes,
    long CreatedUnixMs,
    bool Mono);

internal static class WavStorage
{
    const long MinDiskReserveBytes = 64L * 1024 * 1024; // 64 MiB safety margin
    const int MaxHistoryEntries = 100;
    static readonly HashSet<string> ReservedDeviceNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
    };

    internal static string DefaultSaveFolder(string pluginDataDir)
    {
        try
        {
            string music = Environment.GetFolderPath(Environment.SpecialFolder.MyMusic);
            if (!string.IsNullOrWhiteSpace(music))
                return Path.Combine(music, "SonicRoute Audio Replay");
        }
        catch { }
        return string.IsNullOrWhiteSpace(pluginDataDir)
            ? Path.Combine(Path.GetTempPath(), "SonicRoute Audio Replay")
            : Path.Combine(pluginDataDir, "clips");
    }

    internal static string SanitizeLabel(string? raw, int maxLen = 32)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "Audio";
        var sb = new StringBuilder(Math.Min(raw.Length, maxLen));
        bool lastUnderscore = false;
        foreach (char c in raw.Trim())
        {
            if (char.IsControl(c) || c is '<' or '>' or ':' or '"' or '/' or '\\' or '|' or '?' or '*')
            {
                if (!lastUnderscore && sb.Length > 0) { sb.Append('_'); lastUnderscore = true; }
                continue;
            }
            if (char.IsWhiteSpace(c))
            {
                if (!lastUnderscore && sb.Length > 0) { sb.Append('_'); lastUnderscore = true; }
                continue;
            }
            if (sb.Length + 1 > maxLen) break;
            sb.Append(c);
            lastUnderscore = false;
        }
        string clean = sb.ToString().Trim('_', '.', ' ');
        if (clean.Length > 0 && char.IsHighSurrogate(clean[^1])) clean = clean[..^1];
        if (clean.Length == 0 || ReservedDeviceNames.Contains(clean)) return "Audio";
        return clean;
    }

    internal static bool IsSafeClipFileName(string? name, out string cleanStem)
    {
        cleanStem = "";
        if (string.IsNullOrWhiteSpace(name)) return false;
        string s = name.Trim();
        if (s.EndsWith(".wav", StringComparison.OrdinalIgnoreCase)) s = s[..^4].Trim();
        if (s.Length is 0 or > 96) return false;
        foreach (char c in s)
        {
            if (char.IsControl(c) || c is '<' or '>' or ':' or '"' or '/' or '\\' or '|' or '?' or '*')
                return false;
        }
        s = s.TrimEnd('.', ' ');
        if (s.Length == 0 || ReservedDeviceNames.Contains(s)) return false;
        cleanStem = s;
        return true;
    }

    internal static (bool Ok, string ErrorCode, ClipRecord? Clip) WriteWavAtomic(
        string folder,
        string sourceLabel,
        short[] pcmSamples,
        int sampleRate,
        bool mono)
    {
        if (pcmSamples.Length == 0) return (false, "empty", null);

        string fullFolder;
        try
        {
            fullFolder = Path.GetFullPath(folder);
            Directory.CreateDirectory(fullFolder);
        }
        catch { return (false, "folder_unwritable", null); }

        long dataBytes = (long)pcmSamples.Length * sizeof(short);
        long totalBytes = 44L + dataBytes;

        try
        {
            string? root = Path.GetPathRoot(fullFolder);
            if (!string.IsNullOrEmpty(root))
            {
                var drive = new DriveInfo(root);
                if (drive.IsReady && drive.AvailableFreeSpace < totalBytes + MinDiskReserveBytes)
                    return (false, "disk_low", null);
            }
        }
        catch { /* UNC / virtual path: attempt write directly */ }

        int channels = mono ? 1 : 2;
        int frames = pcmSamples.Length / channels;
        double durationSec = frames / (double)sampleRate;
        string durTag = Math.Max(1, (int)Math.Round(durationSec)).ToString(CultureInfo.InvariantCulture) + "s";
        string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
        string safeLabel = SanitizeLabel(sourceLabel, 28);
        string baseStem = $"Replay_{stamp}_{durTag}_{safeLabel}";

        string targetPath = Path.Combine(fullFolder, baseStem + ".wav");
        for (int n = 2; File.Exists(targetPath) && n < 100; n++)
            targetPath = Path.Combine(fullFolder, $"{baseStem}_{n}.wav");

        string tmpPath = Path.Combine(fullFolder, "." + Guid.NewGuid().ToString("N") + ".wav.tmp");
        try
        {
            using (var fs = new FileStream(tmpPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 65536))
            {
                Span<byte> hdr = stackalloc byte[44];
                WriteWavHeader(hdr, sampleRate, channels, (uint)dataBytes);
                fs.Write(hdr);

                var rawBytes = System.Runtime.InteropServices.MemoryMarshal.AsBytes(pcmSamples.AsSpan());
                fs.Write(rawBytes);
                fs.Flush(true);
            }

            File.Move(tmpPath, targetPath, overwrite: false);
            var rec = new ClipRecord(
                Guid.NewGuid().ToString("N"),
                Path.GetFileName(targetPath),
                targetPath,
                sourceLabel,
                Math.Round(durationSec, 1),
                totalBytes,
                DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                mono);
            return (true, "", rec);
        }
        catch (IOException)
        {
            TryDeleteQuiet(tmpPath);
            return (false, "io_error", null);
        }
        catch (UnauthorizedAccessException)
        {
            TryDeleteQuiet(tmpPath);
            return (false, "folder_unwritable", null);
        }
        catch
        {
            TryDeleteQuiet(tmpPath);
            return (false, "io_error", null);
        }
    }

    static void WriteWavHeader(Span<byte> hdr, int sampleRate, int channels, uint dataBytes)
    {
        hdr[0] = (byte)'R'; hdr[1] = (byte)'I'; hdr[2] = (byte)'F'; hdr[3] = (byte)'F';
        BitConverter.TryWriteBytes(hdr[4..8], (uint)(36 + dataBytes));
        hdr[8] = (byte)'W'; hdr[9] = (byte)'A'; hdr[10] = (byte)'V'; hdr[11] = (byte)'E';
        hdr[12] = (byte)'f'; hdr[13] = (byte)'m'; hdr[14] = (byte)'t'; hdr[15] = (byte)' ';
        BitConverter.TryWriteBytes(hdr[16..20], 16u); // PCM fmt chunk size
        BitConverter.TryWriteBytes(hdr[20..22], (ushort)1); // WAVE_FORMAT_PCM
        BitConverter.TryWriteBytes(hdr[22..24], (ushort)channels);
        BitConverter.TryWriteBytes(hdr[24..28], (uint)sampleRate);
        int blockAlign = channels * 2;
        BitConverter.TryWriteBytes(hdr[28..32], (uint)(sampleRate * blockAlign));
        BitConverter.TryWriteBytes(hdr[32..34], (ushort)blockAlign);
        BitConverter.TryWriteBytes(hdr[34..36], (ushort)16);
        hdr[36] = (byte)'d'; hdr[37] = (byte)'a'; hdr[38] = (byte)'t'; hdr[39] = (byte)'a';
        BitConverter.TryWriteBytes(hdr[40..44], dataBytes);
    }

    static void TryDeleteQuiet(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch { }
    }

    internal static List<ClipRecord> LoadHistory(string dataDir)
    {
        var list = new List<ClipRecord>();
        try
        {
            if (string.IsNullOrWhiteSpace(dataDir)) return list;
            string p = Path.Combine(dataDir, "clips.json");
            if (!File.Exists(p) || new FileInfo(p).Length > 262144) return list;
            using var doc = JsonDocument.Parse(File.ReadAllText(p));
            if (doc.RootElement.ValueKind != JsonValueKind.Array) return list;
            foreach (var item in doc.RootElement.EnumerateArray())
            {
                string id = Wire.Str(item, "id");
                string fileName = Wire.Str(item, "fileName");
                string fullPath = Wire.Str(item, "fullPath");
                string src = Wire.Str(item, "source");
                double dur = Wire.DoubleVal(item, "duration", 0);
                long size = Wire.LongVal(item, "size", 0);
                long created = Wire.LongVal(item, "created", 0);
                bool mono = Wire.BoolVal(item, "mono", false);
                if (id.Length > 0 && fullPath.Length > 0 && File.Exists(fullPath))
                {
                    list.Add(new ClipRecord(id, fileName.Length > 0 ? fileName : Path.GetFileName(fullPath), fullPath, src, dur, size, created, mono));
                    if (list.Count >= MaxHistoryEntries) break;
                }
            }
        }
        catch { }
        return list;
    }

    internal static void SaveHistory(string dataDir, List<ClipRecord> clips)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(dataDir)) return;
            string p = Path.Combine(dataDir, "clips.json");
            var items = new List<object>(Math.Min(clips.Count, MaxHistoryEntries));
            for (int i = 0; i < clips.Count && i < MaxHistoryEntries; i++)
            {
                var c = clips[i];
                items.Add(Wire.Object(
                    ("id", c.Id),
                    ("fileName", c.FileName),
                    ("fullPath", c.FullPath),
                    ("source", c.SourceLabel),
                    ("duration", c.DurationSec),
                    ("size", c.SizeBytes),
                    ("created", c.CreatedUnixMs),
                    ("mono", c.Mono)));
            }
            string payload = Wire.Encode(items);
            File.WriteAllText(p + ".tmp", payload);
            File.Move(p + ".tmp", p, true);
        }
        catch { }
    }

    // Optional retention policy: ONLY removes clips tracked by Audio Replay inside its configured save folder.
    internal static void ApplyRetention(List<ClipRecord> clips, string saveFolder, int maxKeep)
    {
        if (maxKeep <= 0 || clips.Count <= maxKeep) return;
        string normalizedRoot;
        try { normalizedRoot = Path.GetFullPath(saveFolder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar; }
        catch { return; }

        while (clips.Count > maxKeep)
        {
            var oldest = clips[^1];
            clips.RemoveAt(clips.Count - 1);
            try
            {
                string full = Path.GetFullPath(oldest.FullPath);
                if (full.StartsWith(normalizedRoot, StringComparison.OrdinalIgnoreCase) && File.Exists(full))
                    File.Delete(full);
            }
            catch { }
        }
    }

    internal static string FormatBytes(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        if (bytes < 1024 * 1024) return $"{bytes / 1024.0:F0} KB";
        return $"{bytes / (1024.0 * 1024.0):F1} MB";
    }
}
