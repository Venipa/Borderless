using AwAUI.UI;
using Borderless.App.Localization;
using Borderless.App.Models;
using Borderless.App.Native;

namespace Borderless.App.Views;

/// <summary>Monitor, resolution and refresh rate of a rule behind one row, which says what is set while it is closed.</summary>
public partial class ScreenOptions
{
    private readonly RuleScreen _screen = new();
    private IDisposable? _refresh;
    private bool _showsMap;
    private (string Text, bool IsProblem) _summary;

    public string MonitorId { get; set; } = "";

    public Action<string>? MonitorChanged { get; set; }

    public DisplayMode Resolution { get; set; } = DisplayMode.Unchanged;

    public Action<DisplayMode>? ResolutionChanged { get; set; }

    protected override void OnMount() => _refresh = UiRefresh.Subscribe(Invalidate);

    protected override void OnUnmount() => _refresh?.Dispose();

    private void Load()
    {
        var monitors = Monitors.List();
        _screen.Load(MonitorId, Resolution);
        _showsMap = RuleScreen.ShowsMap(monitors, MonitorId);
        _summary = RuleScreen.Summary(monitors, MonitorId, Resolution, _screen.Hint(MonitorId));
    }

    private Node Head() => new Div
    {
        Class = "screen-row",
        Children =
        [
            new Span { Class = "row-icon", Children = [new Svg(Icons.Monitor) { Class = "ico" }] },
            new Div
            {
                Class = "screen-head",
                Children =
                [
                    new Text(Loc.Get(_showsMap ? "ScreenTitle" : "ResolutionLabel")) { Class = "screen-title" },
                    new Text(_summary.Text) { Class = _summary.IsProblem ? "screen-summary screen-problem" : "screen-summary" },
                ],
            },
        ],
    };
}
