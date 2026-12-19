using Borderless.App.Helpers;
using Borderless.App.Models;
using Borderless.App.Native;

namespace Borderless.App.Services;

/// <summary>A monitor Borderless switched: the mode from before and the one it set.</summary>
public sealed record DisplaySwitch(string MonitorId, DisplayMode Before, DisplayMode Set);

/// <summary>A running test; it changes back by itself at <paramref name="EndsAt"/> (Environment.TickCount64).</summary>
public sealed record ModeTest(string MonitorId, int MonitorNumber, DisplayMode Mode, long EndsAt);

/// <summary>
/// Resolution and refresh rate of a monitor while a game runs, and the test that has to be kept before a rule may use a mode.
/// A monitor is only changed back while it still has the mode Borderless set. Thread safe: a test ends on a timer thread.
/// </summary>
public sealed class DisplayModeService : IDisposable
{
    public const int TestMs = 15_000;

    // Games recreate their window around a mode switch.
    private const int GoneMs = 3000;
    private const int RetryMs = 1000;

    private readonly object _gate = new();
    private readonly IDisplays _displays;
    private readonly FrontStateFile _file;
    private readonly Dictionary<Guid, Run> _runs = [];
    private readonly Timer _testTimer;
    private readonly Timer _retryTimer;
    private volatile ModeTest? _test;

    internal DisplayModeService(IDisplays displays, FrontStateFile file)
    {
        _displays = displays;
        _file = file;
        _testTimer = new Timer(_ => EndTest(keep: false));
        _retryTimer = new Timer(_ => RestoreLeftovers());
    }

    public IReadOnlyList<TestedMode> Tested { get; set; } = [];

    public ModeTest? Test => _test;

    /// <summary>
    /// The mode to set for what a rule wants (0 = don't change), or null when nothing should change or the monitor does not list it.
    /// </summary>
    internal static DisplayMode? Resolve(DisplayMode wanted, DisplayMode current, IReadOnlyCollection<DisplayMode> listed)
    {
        if (wanted == DisplayMode.Unchanged)
        {
            return null;
        }

        var size = wanted.Width > 0 ? wanted : current;
        var rates = listed.Where(m => m.SameSize(size)).Select(m => m.Rate).ToList();
        if (rates.Count == 0)
        {
            return null;
        }

        var rate = wanted.Rate > 0 ? wanted.Rate
            : rates.Contains(current.Rate) ? current.Rate
            : rates.Where(r => r < current.Rate).DefaultIfEmpty(rates.Min()).Max();
        var mode = new DisplayMode(size.Width, size.Height, rate);
        return rates.Contains(rate) && mode != current ? mode : null;
    }

    /// <summary>The monitor a rule switches: the chosen one, or the only one when none is chosen.</summary>
    internal static MonitorEntry? FindMonitor(string monitorId, List<MonitorEntry> monitors) =>
        string.IsNullOrEmpty(monitorId) ? monitors.Count == 1 ? monitors[0] : null : Monitors.Find(monitors, monitorId);

    /// <summary>A rule's monitor and the mode it has without Borderless.</summary>
    internal (MonitorEntry? Monitor, DisplayMode Normal) Read(string monitorId) =>
        FindMonitor(monitorId, _displays.Monitors()) is { } monitor && (FindSwitch(monitor.Id)?.Before ?? _displays.Current(monitor)) is { } normal
            ? (monitor, normal)
            : (null, DisplayMode.Unchanged);

    internal List<DisplayMode> Modes(MonitorEntry monitor) => _displays.Modes(monitor);

    /// <summary>A game or a test holds a mode on this monitor, or it could not be changed back yet.</summary>
    public bool IsSwitched(string monitorId) => FindSwitch(monitorId) is not null;

    public bool IsTested(string monitorId, DisplayMode mode) => Tested.Any(t => SameId(t.MonitorId, monitorId) && t.Mode == mode);

    /// <summary>Startup and after a failed change back: puts back every monitor that no game and no test holds.</summary>
    public void RestoreLeftovers()
    {
        lock (_gate)
        {
            var left = _file.State.Displays.Where(d => !SameId(d.MonitorId, _test?.MonitorId) && !_runs.Values.Any(r => SameId(d.MonitorId, r.Holds)));
            var failed = left.Count(d => !ChangeBack(d));
            _retryTimer.Change(failed > 0 ? RetryMs : Timeout.Infinite, Timeout.Infinite);
        }
    }

    /// <summary>Every tick: the enabled rules and the ids of those that match a window now.</summary>
    internal void Sync(IReadOnlyList<ProcessRule> rules, HashSet<Guid> running, long now)
    {
        lock (_gate)
        {
            foreach (var (id, run) in _runs.ToList())
            {
                run.GoneSince = running.Contains(id) ? null : run.GoneSince ?? now;
                var rule = rules.FirstOrDefault(r => r.Id == id);
                if (rule is null || now - run.GoneSince >= GoneMs)
                {
                    _runs.Remove(id);
                    LetGo(run);
                }
                else if (run.Tried is { } tried && tried != Wish.Of(rule))
                {
                    if (HoldsWhatItWants(run, rule))
                    {
                        run.Tried = Wish.Of(rule);
                        continue;
                    }

                    run.Tried = null;
                    LetGo(run);
                }
            }

            foreach (var rule in rules.Where(r => running.Contains(r.Id) && r.Resolution != DisplayMode.Unchanged))
            {
                if (!_runs.TryGetValue(rule.Id, out var run))
                {
                    _runs[rule.Id] = run = new Run();
                }

                if (run.Tried is null)
                {
                    TryHold(rule, run);
                }
            }
        }
    }

    /// <summary>Pause or no rules left: every game's mode back now.</summary>
    public void Release()
    {
        lock (_gate)
        {
            if (_runs.Count > 0)
            {
                _runs.Clear();
                RestoreLeftovers();
            }
        }
    }

    /// <summary>Switches the monitor until <see cref="EndTest"/>, at most <see cref="TestMs"/>. False when Windows refused or it is in use.</summary>
    public bool StartTest(string monitorId, DisplayMode wanted)
    {
        lock (_gate)
        {
            if (_test is not null
                || FindMonitor(monitorId, _displays.Monitors()) is not { } monitor
                || IsSwitched(monitor.Id)
                || _displays.Current(monitor) is not { } current
                || Resolve(wanted, current, _displays.Modes(monitor)) is not { } mode
                || !Switch(monitor, current, mode))
            {
                return false;
            }

            _test = new ModeTest(monitor.Id, monitor.Number, mode, Environment.TickCount64 + TestMs);
            _testTimer.Change(TestMs, Timeout.Infinite);
            return true;
        }
    }

    /// <summary>Changes back; with <paramref name="keep"/> returns the mode to remember, unless the time was already up.</summary>
    public TestedMode? EndTest(bool keep)
    {
        lock (_gate)
        {
            if (_test is not { } test)
            {
                return null;
            }

            _test = null;
            _testTimer.Change(Timeout.Infinite, Timeout.Infinite);
            RestoreLeftovers();
            UiRefresh.Request();
            return keep ? new TestedMode(test.MonitorId, test.Mode) : null;
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _test = null;
            _runs.Clear();
            RestoreLeftovers();
            _testTimer.Dispose();
            _retryTimer.Dispose();
        }
    }

    private void TryHold(ProcessRule rule, Run run)
    {
        // An untested mode is only looked at again after a test or an edit.
        if (run.Untested == (Wish.Of(rule), Tested)
            || FindMonitor(rule.MonitorId, _displays.Monitors()) is not { } monitor
            || IsSwitched(monitor.Id)
            || _displays.Current(monitor) is not { } current)
        {
            return;
        }

        var mode = Resolve(rule.Resolution, current, _displays.Modes(monitor));
        if (mode is not null && !IsTested(monitor.Id, mode))
        {
            run.Untested = (Wish.Of(rule), Tested);
            return;
        }

        run.Tried = Wish.Of(rule);
        if (mode is not null && Switch(monitor, current, mode))
        {
            run.Holds = monitor.Id;
        }
    }

    private bool HoldsWhatItWants(Run run, ProcessRule rule) =>
        run.Holds is { } held
        && FindSwitch(held) is { } last
        && FindMonitor(rule.MonitorId, _displays.Monitors()) is { } monitor
        && SameId(monitor.Id, held)
        && Resolve(rule.Resolution, last.Before, _displays.Modes(monitor)) == last.Set;

    private void LetGo(Run run)
    {
        if (run.Holds is not null)
        {
            run.Holds = null;
            RestoreLeftovers();
        }
    }

    private bool Switch(MonitorEntry monitor, DisplayMode before, DisplayMode mode)
    {
        var entry = new DisplaySwitch(monitor.Id, before, mode);
        if (!_file.Update(s => s.Displays = [.. s.Displays, entry]) || !_displays.Set(monitor, mode))
        {
            Forget(entry);
            return false;
        }

        // Windows can report a 59.94 Hz mode as 59 or 60, whichever was not asked for.
        if (_displays.Current(monitor) is { } now && now != mode && now.SameSize(mode) && Math.Abs(now.Rate - mode.Rate) == 1)
        {
            _file.Update(s => s.Displays = s.Displays.ConvertAll(d => d == entry ? entry with { Set = now } : d));
        }

        UiRefresh.Request();
        return true;
    }

    /// <summary>False when it has to be tried again: Windows refused, or the monitor is not connected.</summary>
    private bool ChangeBack(DisplaySwitch last)
    {
        if (Monitors.Find(_displays.Monitors(), last.MonitorId) is not { } monitor || _displays.Current(monitor) is not { } current)
        {
            return false;
        }

        if (current == last.Set && !_displays.Set(monitor, _displays.Saved(monitor) == last.Before ? null : last.Before))
        {
            return false;
        }

        Forget(last);
        UiRefresh.Request();
        return true;
    }

    private void Forget(DisplaySwitch entry) => _file.Update(s => s.Displays = s.Displays.Where(d => d != entry).ToList());

    private DisplaySwitch? FindSwitch(string monitorId) => _file.State.Displays.Find(d => SameId(d.MonitorId, monitorId));

    private static bool SameId(string a, string? b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private readonly record struct Wish(string MonitorId, DisplayMode Mode)
    {
        public static Wish Of(ProcessRule rule) => new(rule.MonitorId, rule.Resolution);
    }

    /// <summary>One game run: from its first window until it had none for <see cref="GoneMs"/>.</summary>
    private sealed class Run
    {
        /// <summary>What was decided for this run, so a refused mode or a change by the user is not fought.</summary>
        public Wish? Tried { get; set; }

        public (Wish, IReadOnlyList<TestedMode>) Untested { get; set; }

        public string? Holds { get; set; }

        public long? GoneSince { get; set; }
    }
}
