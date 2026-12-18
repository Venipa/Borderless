using System.Diagnostics;
using System.IO;
using System.Text.Json;
using Borderless.App.Helpers;

namespace Borderless.App.Services;

/// <summary>A game Borderless lowered, with the level it had before; on disk so a crash never leaves it quiet.</summary>
public sealed class LoweredAudioEntry
{
    public int ProcessId { get; set; }

    public DateTime? ProcessStartTimeUtc { get; set; }

    public float Level { get; set; }

    public bool Muted { get; set; }
}

/// <summary>
/// lowered-audio.json next to settings.json: one entry per process while it is lowered.
/// </summary>
public sealed class LoweredAudioStore
{
    private readonly string _filePath;
    private readonly Dictionary<int, LoweredAudioEntry> _entries = new();

    public LoweredAudioStore(string folder)
    {
        Directory.CreateDirectory(folder);
        _filePath = Path.Combine(folder, "lowered-audio.json");
    }

    public void Set(int processId, float level, bool muted)
    {
        if (_entries.TryGetValue(processId, out var entry) && entry.Level == level && entry.Muted == muted)
        {
            return;
        }

        _entries[processId] = new LoweredAudioEntry
        {
            ProcessId = processId,
            ProcessStartTimeUtc = entry?.ProcessStartTimeUtc ?? TryGetStartTimeUtc(processId),
            Level = level,
            Muted = muted,
        };
        Write();
    }

    public void Remove(int processId)
    {
        if (_entries.Remove(processId))
        {
            Write();
        }
    }

    /// <summary>Startup, before the engine runs: puts back what a previous run left lowered, then deletes the file.</summary>
    public void RestoreLeftovers(Action<int, float> restore)
    {
        foreach (var entry in Load())
        {
            if (ShouldRestore(entry, TryGetStartTimeUtc(entry.ProcessId)))
            {
                restore(entry.ProcessId, entry.Level);
            }
        }

        try
        {
            File.Delete(_filePath);
        }
        catch
        {
            // Next lowering rewrites it anyway.
        }
    }

    internal IReadOnlyList<LoweredAudioEntry> Load()
    {
        try
        {
            return File.Exists(_filePath)
                ? JsonSerializer.Deserialize(File.ReadAllText(_filePath), AppJson.Default.ListLoweredAudioEntry) ?? []
                : [];
        }
        catch
        {
            return [];
        }
    }

    /// <summary>Same process only: a reused process id has another start time. Unknown start times are never restored.</summary>
    internal static bool ShouldRestore(LoweredAudioEntry entry, DateTime? currentStartUtc) =>
        entry.ProcessStartTimeUtc is { } saved && currentStartUtc == saved;

    internal static DateTime? TryGetStartTimeUtc(int processId)
    {
        try
        {
            using var process = Process.GetProcessById(processId);
            return process.StartTime.ToUniversalTime();
        }
        catch
        {
            return null;
        }
    }

    private void Write()
    {
        try
        {
            if (_entries.Count == 0)
            {
                File.Delete(_filePath);
            }
            else
            {
                AtomicFile.WriteAllText(_filePath, JsonSerializer.Serialize(_entries.Values.ToList(), AppJson.Default.ListLoweredAudioEntry));
            }
        }
        catch
        {
            // Losing this file only loses crash recovery, never the game's audio.
        }
    }
}
