using System.Globalization;
using AwAUI.UI;
using Borderless.App.Localization;
using Borderless.App.Native;

namespace Borderless.App.Views;

/// <summary>The connected monitors as they are arranged; click one to choose it, click it again for none.</summary>
public partial class MonitorMap
{
    private List<MonitorEntry> _monitors = Monitors.List();
    private IDisposable? _refresh;

    /// <summary>Device interface path of the chosen monitor; empty = none.</summary>
    public string Value { get; set; } = "";

    public Action<string>? Changed { get; set; }

    protected override void OnMount() => _refresh = UiRefresh.Subscribe(() =>
    {
        _monitors = Monitors.List();
        Invalidate();
    });

    protected override void OnUnmount() => _refresh?.Dispose();

    private int Left => _monitors.Min(m => m.Bounds.Left);

    private int Top => _monitors.Min(m => m.Bounds.Top);

    private int TotalWidth => _monitors.Max(m => m.Bounds.Right) - Left;

    private int TotalHeight => _monitors.Max(m => m.Bounds.Bottom) - Top;

    // At most 150px high, so stacked or portrait monitors don't fill the page.
    private string AreaStyle => _monitors.Count == 0
        ? "display: none"
        : string.Create(CultureInfo.InvariantCulture, $"aspect-ratio: {TotalWidth} / {TotalHeight}; max-width: {150.0 * TotalWidth / TotalHeight:0}px");

    private string PlaceStyle(MonitorEntry m) => string.Create(CultureInfo.InvariantCulture,
        $"left: {100.0 * (m.Bounds.Left - Left) / TotalWidth:0.##}%; top: {100.0 * (m.Bounds.Top - Top) / TotalHeight:0.##}%; width: {100.0 * m.Width / TotalWidth:0.##}%; height: {100.0 * m.Height / TotalHeight:0.##}%");

    private bool IsChosen(MonitorEntry monitor) => string.Equals(monitor.Id, Value, StringComparison.OrdinalIgnoreCase);

    private static string Size(MonitorEntry m) => $"{m.Width} × {m.Height}" + (m.IsMain ? $" · {Loc.Get("MonitorMain")}" : "");

    private static string Describe(MonitorEntry m) => $"{Loc.Get("MonitorLabel")} {m.Number}, {Size(m)}";
}
