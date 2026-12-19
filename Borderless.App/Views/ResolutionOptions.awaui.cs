using Borderless.App.Localization;
using Borderless.App.Models;
using Borderless.App.Native;
using Borderless.App.Services;

namespace Borderless.App.Views;

/// <summary>Resolution and refresh rate of the rule's monitor while the game runs, from what Windows lists for it.</summary>
public partial class ResolutionOptions
{
    private IDisposable? _refresh;
    private MonitorEntry? _monitor;
    private DisplayMode _normal = DisplayMode.Unchanged;
    private List<DisplayMode> _modes = [];
    private DisplayMode? _mode;
    private DisplayMode? _refused;

    public string MonitorId { get; set; } = "";

    /// <summary>What the rule wants; 0 = don't change.</summary>
    public DisplayMode Value { get; set; } = DisplayMode.Unchanged;

    public Action<DisplayMode>? Changed { get; set; }

    private static DisplayModeService Service => BorderlessApp.MainViewModel.DisplayModes;

    protected override void OnMount() => _refresh = UiRefresh.Subscribe(Invalidate);

    protected override void OnUnmount() => _refresh?.Dispose();

    internal static string ModeText(DisplayMode mode) => $"{SizeText(mode)}, {RateText(mode.Rate)}";

    private void Load()
    {
        var (monitor, normal) = Service.Read(MonitorId);
        // Listing takes about 20 ms, too long for every redraw.
        if (monitor?.Id != _monitor?.Id || normal != _normal)
        {
            _modes = monitor is null ? [] : Service.Modes(monitor);
        }

        (_monitor, _normal) = (monitor, normal);
        _mode = DisplayModeService.Resolve(Value, _normal, _modes);
    }

    // First entry = don't change. A saved size or rate the monitor does not list stays in the list.
    private List<DisplayMode> Sizes =>
        [.. _modes.Select(m => m with { Rate = 0 }).Prepend(DisplayMode.Unchanged).Append(Value with { Rate = 0 }).Distinct()];

    private List<int> Rates => [.. RatesFor(Value).Prepend(0).Append(Value.Rate).Distinct()];

    private IEnumerable<int> RatesFor(DisplayMode size) =>
        _modes.Where(m => m.SameSize(size.Width > 0 ? size : _normal)).Select(m => m.Rate);

    private bool CanTest => _monitor is not null && _mode is not null && !Service.IsSwitched(_monitor.Id);

    private string? Hint =>
        _monitor is null ? string.IsNullOrEmpty(MonitorId) ? Loc.Get("ResolutionChooseMonitor") : null
        : Value == DisplayMode.Unchanged ? null
        : _mode is null ? Loc.Get(RatesFor(Value).Any(r => Value.Rate == 0 || r == Value.Rate) ? "ResolutionSame" : "ResolutionNotOffered")
        : Service.IsTested(_monitor.Id, _mode) ? Loc.Get("ResolutionTested")
        : Loc.Get(_mode == _refused ? "ResolutionRefused" : "ResolutionUntested");

    private void OnSizeChanged(int index)
    {
        if (index >= 0 && index < Sizes.Count)
        {
            var size = Sizes[index];
            Changed?.Invoke(size with { Rate = RatesFor(size).Contains(Value.Rate) ? Value.Rate : 0 });
        }
    }

    private void OnRateChanged(int index)
    {
        if (index >= 0 && index < Rates.Count)
        {
            Changed?.Invoke(Value with { Rate = Rates[index] });
        }
    }

    private void StartTest()
    {
        _refused = Service.StartTest(MonitorId, Value) ? null : _mode;
        Invalidate();
    }

    private static string? SizeText(object? item) =>
        item is DisplayMode size ? size.Width == 0 ? Loc.Get("DontChange") : $"{size.Width} × {size.Height}" : null;

    private static string? RateText(object? item) =>
        item is int rate ? rate == 0 ? Loc.Get("DontChange") : Loc.Format("RefreshRateHz", rate) : null;
}
