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

    /// <summary>Set for an app lowered by "Lower other apps": its executable name; the process does not matter then.</summary>
    public string? App { get; set; }

    /// <summary>The game's executable name, for when it closed together with Borderless.</summary>
    public string? Name { get; set; }

    /// <summary>The level it was lowered to; an app only gets its level back while it still has this one.</summary>
    public float SetLevel { get; set; }
}

/// <summary>
/// lowered-audio.json next to settings.json: one entry per process while it is lowered, and one per lowered app until a
/// session of it got its level back (Windows remembers levels per app, so one that closed while lowered starts quiet).
/// </summary>
public sealed class LoweredAudioStore
{
    private readonly string _filePath;
    private readonly Dictionary<int, LoweredAudioEntry> _entries = new();
    private readonly Dictionary<string, LoweredAudioEntry> _apps = new(StringComparer.OrdinalIgnoreCase);

    public LoweredAudioStore(string folder)
    {
        Directory.CreateDirectory(folder);
        _filePath = Path.Combine(folder, "lowered-audio.json");
    }

    public void Set(int processId, float level, bool muted, string? name = null, float setLevel = 0)
    {
        if (_entries.TryGetValue(processId, out var entry) && entry.Level == level && entry.Muted == muted && entry.SetLevel == setLevel)
        {
            return;
        }

        _entries[processId] = new LoweredAudioEntry
        {
            ProcessId = processId,
            ProcessStartTimeUtc = entry?.ProcessStartTimeUtc ?? TryGetStartTimeUtc(processId),
            Level = level,
            Muted = muted,
            Name = name,
            SetLevel = setLevel,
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

    public bool HasApps => _apps.Count > 0;

    public LoweredAudioEntry? FindApp(string app) => _apps.GetValueOrDefault(app);

    public void SetApp(string app, float level, float setLevel)
    {
        if (FindApp(app) is { } entry && entry.Level == level && entry.SetLevel == setLevel)
        {
            return;
        }

        _apps[app] = new LoweredAudioEntry { App = app, Level = level, SetLevel = setLevel };
        Write();
    }

    public void RemoveApp(string app)
    {
        if (_apps.Remove(app))
        {
            Write();
        }
    }

    /// <summary>Startup, before the engine runs: puts back games a previous run left lowered, and keeps the apps for the audio service.</summary>
    public void RestoreLeftovers(Action<int, float> restore)
    {
        foreach (var entry in Load())
        {
            if (entry.App is { } app)
            {
                _apps[app] = entry;
            }
            else if (ShouldRestore(entry, TryGetStartTimeUtc(entry.ProcessId)))
            {
                restore(entry.ProcessId, entry.Level);
            }
            else if (entry is { Muted: false, Name: { } name } && entry.SetLevel < entry.Level)
            {
                _apps[name] = new LoweredAudioEntry { App = name, Level = entry.Level, SetLevel = entry.SetLevel };
            }
        }

        Write();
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
            if (_entries.Count + _apps.Count == 0)
            {
                File.Delete(_filePath);
            }
            else
            {
                AtomicFile.WriteAllText(_filePath, JsonSerializer.Serialize(_entries.Values.Concat(_apps.Values).ToList(), AppJson.Default.ListLoweredAudioEntry));
            }
        }
        catch
        {
            // Losing this file only loses crash recovery, never the game's audio.
        }
    }
}
