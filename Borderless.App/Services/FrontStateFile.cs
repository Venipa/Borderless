using System.IO;
using System.Text.Json;
using Borderless.App.Helpers;
using Borderless.App.Models;

namespace Borderless.App.Services;

/// <summary>front-state.json: what is changed right now, on disk before it is changed so a crash leaves nothing behind.</summary>
public sealed class FrontState
{
    public PlanSwitch? Plan { get; set; }

    public PrioritySwitch? Priority { get; set; }

    public List<long> HiddenTaskbars { get; set; } = [];

    public List<DisplaySwitch> Displays { get; set; } = [];
}

/// <summary>Shared by the services that change something for a game. Lists are replaced, never changed in place, so any thread can read them.</summary>
public sealed class FrontStateFile
{
    private readonly object _gate = new();
    private readonly string _filePath;

    public FrontStateFile(string folder)
    {
        _filePath = Path.Combine(folder, "front-state.json");
        State = Load();
    }

    public FrontState State { get; }

    /// <summary>False when the change is not on disk.</summary>
    public bool Update(Action<FrontState> change)
    {
        lock (_gate)
        {
            change(State);
            try
            {
                if (State is { Plan: null, Priority: null, HiddenTaskbars.Count: 0, Displays.Count: 0 })
                {
                    File.Delete(_filePath);
                }
                else
                {
                    AtomicFile.WriteAllText(_filePath, JsonSerializer.Serialize(State, AppJson.Default.FrontState));
                }

                return true;
            }
            catch
            {
                return false;
            }
        }
    }

    private FrontState Load()
    {
        try
        {
            var state = File.Exists(_filePath)
                ? JsonSerializer.Deserialize(File.ReadAllText(_filePath), AppJson.Default.FrontState) ?? new FrontState()
                : new FrontState();
            state.Displays = state.Displays?.Where(d => d is { MonitorId: not null, Before: not null, Set: not null }).ToList() ?? [];
            return state;
        }
        catch
        {
            return new FrontState();
        }
    }
}
