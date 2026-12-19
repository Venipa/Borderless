using System.IO;
using System.Text.Json;
using Borderless.App.Helpers;
using Borderless.App.Models;
using Borderless.App.Native;

namespace Borderless.App.Services;

/// <summary>A power plan or priority Borderless replaced: what was there and what it set.</summary>
public sealed record PlanSwitch(Guid Before, Guid Set);

public sealed record PrioritySwitch(int ProcessId, DateTime? ProcessStartTimeUtc, uint Before, uint Set);

/// <summary>front-state.json: what is changed right now, on disk before it is changed so a crash leaves nothing behind.</summary>
public sealed class FrontState
{
    public PlanSwitch? Plan { get; set; }

    public PrioritySwitch? Priority { get; set; }

    public List<long> HiddenTaskbars { get; set; } = [];
}

/// <summary>
/// Process priority, power plan and hidden taskbar of the game in front. Each is set once per switch and only put back while
/// it still has the value Borderless set, so another program (Process Lasso, power tools) always wins. UI thread only.
/// </summary>
public sealed class FrontEffectsService : IDisposable
{
    // Alt+Tab and Start often close right away again; showing the taskbar for that moment would only flicker.
    private const int TaskbarDelayMs = 250;

    private static readonly string[] TaskbarClasses = ["Shell_TrayWnd", "Shell_SecondaryTrayWnd"];

    private readonly string _filePath;
    private FrontState _state = new();
    private Front? _front;
    private nint _taskbarMonitor;
    private int _taskbarVersion;

    // Open while its priority is raised, so a reused process id is never mistaken for the game.
    private nint _process;

    public FrontEffectsService(string folder) => _filePath = Path.Combine(folder, "front-state.json");

    /// <summary>Startup, before the engine runs: puts back what a previous run left changed.</summary>
    public void RestoreLeftovers()
    {
        _state = Load();
        ShowTaskbars(0);
        if (_state.Priority is { ProcessStartTimeUtc: { } start } priority && LoweredAudioStore.TryGetStartTimeUtc(priority.ProcessId) == start)
        {
            _process = OpenForPriority(priority.ProcessId);
        }

        RestorePriority();
        SwitchPlan(null);
    }

    /// <summary>The game in front and its rule; null when no rule matches the window in front.</summary>
    public void Apply(ProcessRule? rule, int processId, nint hwnd)
    {
        ApplyTaskbar(rule is { HideTaskbar: true } ? NativeMethods.MonitorFromWindow(hwnd, NativeMethods.MonitorDefaultToNearest) : 0);

        Front? front = rule is null ? null : new Front(processId, rule.Priority, rule.PowerPlan);
        if (front == _front)
        {
            return;
        }

        _front = front;
        RestorePriority();
        if (rule is not null && PriorityClass(rule.Priority) is { } priority)
        {
            SetPriority(processId, priority);
        }

        SwitchPlan(rule?.PowerPlan);
    }

    /// <summary>Pause, no rules left, exit: everything back now.</summary>
    public void Release()
    {
        Apply(null, 0, 0);
        _taskbarVersion++;
        ShowTaskbars(0);
    }

    public void Dispose() => Release();

    /// <summary>Only a value that is still the one Borderless set may be replaced.</summary>
    internal static bool StillOurs<T>(T set, T current) => EqualityComparer<T>.Default.Equals(set, current);

    /// <summary>
    /// The plan to activate (null = none) and what to remember, for the plan the rule in front wants (null = the one from before).
    /// A plan another program chose meanwhile becomes the one to come back to.
    /// </summary>
    internal static (Guid? Activate, PlanSwitch? Next) NextPlan(PlanSwitch? last, Guid current, Guid? wanted)
    {
        var before = last is not null && StillOurs(last.Set, current) ? last.Before : current;
        var target = wanted ?? before;
        return (target == current ? null : target, target == before ? null : new PlanSwitch(before, target));
    }

    internal static uint? PriorityClass(GamePriority priority) => priority switch
    {
        GamePriority.AboveNormal => NativeMethods.AboveNormalPriorityClass,
        GamePriority.High => NativeMethods.HighPriorityClass,
        _ => null
    };

    private void SwitchPlan(string? plan)
    {
        Guid? wanted = Guid.TryParse(plan, out var id) && PowerPlans.List().Exists(p => p.Id == id) ? id : null;
        if ((wanted is null && _state.Plan is null) || PowerPlans.Active() is not { } current)
        {
            return;
        }

        var last = _state.Plan;
        var (activate, next) = NextPlan(last, current, wanted);
        if (next is not null)
        {
            _state.Plan = next;
            Save();
        }

        var done = activate is not { } target || PowerPlans.Activate(target);
        _state.Plan = done ? next : last;
        Save();
    }

    private void SetPriority(int processId, uint priority)
    {
        // Elevated and anti-cheat protected games refuse this; they just keep their priority.
        _process = OpenForPriority(processId);
        var before = _process == 0 ? 0 : NativeMethods.GetPriorityClass(_process);
        if (before != 0 && before != priority)
        {
            _state.Priority = new PrioritySwitch(processId, LoweredAudioStore.TryGetStartTimeUtc(processId), before, priority);
            Save();
            if (NativeMethods.SetPriorityClass(_process, priority))
            {
                return;
            }

            _state.Priority = null;
            Save();
        }

        CloseProcess();
    }

    private void RestorePriority()
    {
        if (_state.Priority is not { } last)
        {
            return;
        }

        if (_process != 0 && StillOurs(last.Set, NativeMethods.GetPriorityClass(_process)))
        {
            _ = NativeMethods.SetPriorityClass(_process, last.Before);
        }

        CloseProcess();
        _state.Priority = null;
        Save();
    }

    private static nint OpenForPriority(int processId) =>
        NativeMethods.OpenProcess(NativeMethods.ProcessSetInformation | NativeMethods.ProcessQueryLimitedInformation, false, processId);

    private void CloseProcess()
    {
        if (_process != 0)
        {
            NativeMethods.CloseHandle(_process);
            _process = 0;
        }
    }

    /// <summary>Hides the taskbar on this monitor (0 = none). Once per switch: one that Explorer or another program shows again stays.</summary>
    private void ApplyTaskbar(nint monitor)
    {
        if (monitor == _taskbarMonitor)
        {
            return;
        }

        _taskbarMonitor = monitor;
        var version = ++_taskbarVersion;
        if (monitor == 0)
        {
            _ = Task.Delay(TaskbarDelayMs).ContinueWith(_ => UiDispatch.Post(() =>
            {
                if (version == _taskbarVersion)
                {
                    ShowTaskbars(0);
                }
            }), TaskScheduler.Default);
            return;
        }

        ShowTaskbars(monitor);
        var bars = FindTaskbars().Where(b => NativeMethods.IsWindowVisible(b) && MonitorOf(b) == monitor).ToList();
        if (bars.Count == 0)
        {
            return;
        }

        _state.HiddenTaskbars.AddRange(bars.Select(b => (long)b));
        Save();
        bars.ForEach(b => NativeMethods.ShowWindow(b, NativeMethods.SwHide));
    }

    /// <summary>Shows the taskbars Borderless hid, except on one monitor.</summary>
    private void ShowTaskbars(nint exceptMonitor)
    {
        if (_state.HiddenTaskbars.RemoveAll(bar =>
            {
                var hwnd = (nint)bar;
                // Explorer restarted: the handle is gone or belongs to another window.
                if (!TaskbarClasses.Contains(NativeMethods.ReadClassName(hwnd)))
                {
                    return true;
                }

                if (exceptMonitor != 0 && MonitorOf(hwnd) == exceptMonitor && !NativeMethods.IsWindowVisible(hwnd))
                {
                    return false;
                }

                if (!NativeMethods.IsWindowVisible(hwnd))
                {
                    NativeMethods.ShowWindow(hwnd, NativeMethods.SwShowNa);
                }

                return true;
            }) > 0)
        {
            Save();
        }
    }

    private static nint MonitorOf(nint hwnd) => NativeMethods.MonitorFromWindow(hwnd, NativeMethods.MonitorDefaultToNearest);

    private static IEnumerable<nint> FindTaskbars()
    {
        foreach (var name in TaskbarClasses)
        {
            for (nint bar = 0; (bar = NativeMethods.FindWindowEx(0, bar, name, null)) != 0;)
            {
                yield return bar;
            }
        }
    }

    private FrontState Load()
    {
        try
        {
            return File.Exists(_filePath)
                ? JsonSerializer.Deserialize(File.ReadAllText(_filePath), AppJson.Default.FrontState) ?? new FrontState()
                : new FrontState();
        }
        catch
        {
            return new FrontState();
        }
    }

    private void Save()
    {
        try
        {
            if (_state is { Plan: null, Priority: null, HiddenTaskbars.Count: 0 })
            {
                File.Delete(_filePath);
            }
            else
            {
                AtomicFile.WriteAllText(_filePath, JsonSerializer.Serialize(_state, AppJson.Default.FrontState));
            }
        }
        catch
        {
            // Losing this file only loses crash recovery.
        }
    }

    private sealed record Front(int ProcessId, GamePriority Priority, string? PowerPlan);
}
