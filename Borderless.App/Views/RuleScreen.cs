using Borderless.App.Localization;
using Borderless.App.Models;
using Borderless.App.Native;
using Borderless.App.Services;

namespace Borderless.App.Views;

/// <summary>What a rule wants for its monitor, compared with what that monitor has and offers.</summary>
internal sealed class RuleScreen
{
    private List<DisplayMode> _modes = [];
    private DisplayMode? _refused;

    public static DisplayModeService Service => BorderlessApp.MainViewModel.DisplayModes;

    public MonitorEntry? Monitor { get; private set; }

    public DisplayMode Normal { get; private set; } = DisplayMode.Unchanged;

    public DisplayMode Wanted { get; private set; } = DisplayMode.Unchanged;

    /// <summary>The mode the rule switches to; null = none.</summary>
    public DisplayMode? Mode { get; private set; }

    public IReadOnlyList<DisplayMode> Modes => _modes;

    public void Load(string monitorId, DisplayMode wanted)
    {
        var (monitor, normal) = Service.Read(monitorId);
        // Listing takes about 20 ms, too long for every redraw.
        if (monitor?.Id != Monitor?.Id || normal != Normal)
        {
            _modes = monitor is null ? [] : Service.Modes(monitor);
        }

        (Monitor, Normal, Wanted) = (monitor, normal, wanted);
        Mode = DisplayModeService.Resolve(wanted, normal, _modes);
    }

    public IEnumerable<int> RatesFor(DisplayMode size) =>
        _modes.Where(m => m.SameSize(size.Width > 0 ? size : Normal)).Select(m => m.Rate);

    public bool CanTest => Monitor is not null && Mode is not null && !Service.IsSwitched(Monitor.Id);

    public void StartTest(string monitorId) => _refused = Service.StartTest(monitorId, Wanted) ? null : Mode;

    /// <summary>Text key for the state of the wanted mode; null = nothing to say.</summary>
    public string? Hint(string monitorId) =>
        Monitor is null ? string.IsNullOrEmpty(monitorId) ? "ResolutionChooseMonitor" : null
        : Wanted == DisplayMode.Unchanged ? null
        : Mode is null ? RatesFor(Wanted).Any(r => Wanted.Rate == 0 || r == Wanted.Rate) ? "ResolutionSame" : "ResolutionNotOffered"
        : Service.IsTested(Monitor.Id, Mode) ? "ResolutionTested"
        : Mode == _refused ? "ResolutionRefused" : "ResolutionUntested";

    /// <summary>With one monitor there is nothing to choose, unless the rule has one that is not connected.</summary>
    internal static bool ShowsMap(IReadOnlyList<MonitorEntry> monitors, string monitorId) =>
        monitors.Count > 1 || IsMissing(monitors, monitorId);

    /// <summary>The second line of the closed row, and whether something there needs attention.</summary>
    internal static (string Text, bool IsProblem) Summary(IReadOnlyList<MonitorEntry> monitors, string monitorId, DisplayMode wanted, string? hint)
    {
        if (IsMissing(monitors, monitorId))
        {
            return (Loc.Get("ScreenMonitorMissing"), true);
        }

        if (wanted != DisplayMode.Unchanged && hint is "ResolutionChooseMonitor" or "ResolutionNotOffered" or "ResolutionRefused")
        {
            return (Loc.Get(hint), true);
        }

        var map = ShowsMap(monitors, monitorId);
        List<string> parts = [];
        if (map && Monitors.Find(monitors, monitorId) is { } monitor)
        {
            parts.Add($"{Loc.Get("MonitorLabel")} {monitor.Number}");
        }

        if (wanted.Width > 0)
        {
            parts.Add($"{wanted.Width} × {wanted.Height}");
        }

        if (wanted.Rate > 0)
        {
            parts.Add(Loc.Format("RefreshRateHz", wanted.Rate));
        }

        if (parts.Count == 0)
        {
            return (Loc.Get(map ? "ScreenUnchanged" : "ResolutionUnchanged"), false);
        }

        var untested = hint == "ResolutionUntested";
        if (untested)
        {
            parts.Add(Loc.Get("ScreenUntested"));
        }

        return (string.Join(" · ", parts), untested);
    }

    private static bool IsMissing(IReadOnlyList<MonitorEntry> monitors, string monitorId) =>
        !string.IsNullOrEmpty(monitorId) && Monitors.Find(monitors, monitorId) is null;
}
