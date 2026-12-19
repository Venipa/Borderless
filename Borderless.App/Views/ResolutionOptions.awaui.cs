using Borderless.App.Localization;
using Borderless.App.Models;

namespace Borderless.App.Views;

/// <summary>Resolution and refresh rate of the rule's monitor while the game runs, from what Windows lists for it.</summary>
public partial class ResolutionOptions
{
    public string MonitorId { get; set; } = "";

    /// <summary>Loaded by the owner before each redraw.</summary>
    internal RuleScreen Screen { get; set; } = new();

    public Action<DisplayMode>? Changed { get; set; }

    // Screen is the same object on every redraw, so comparing it would skip changes inside it.
    protected override bool PropsEqual(AwAUI.UI.Component other) => false;

    private DisplayMode Value => Screen.Wanted;

    private string? Hint => Screen.Hint(MonitorId) is { } key ? Loc.Get(key) : null;

    internal static string ModeText(DisplayMode mode) => $"{SizeText(mode)}, {RateText(mode.Rate)}";

    // First entry = don't change. A saved size or rate the monitor does not list stays in the list.
    private List<DisplayMode> Sizes =>
        [.. Screen.Modes.Select(m => m with { Rate = 0 }).Prepend(DisplayMode.Unchanged).Append(Value with { Rate = 0 }).Distinct()];

    private List<int> Rates => [.. Screen.RatesFor(Value).Prepend(0).Append(Value.Rate).Distinct()];

    private void OnSizeChanged(int index)
    {
        if (index >= 0 && index < Sizes.Count)
        {
            var size = Sizes[index];
            Changed?.Invoke(size with { Rate = Screen.RatesFor(size).Contains(Value.Rate) ? Value.Rate : 0 });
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
        Screen.StartTest(MonitorId);
        UiRefresh.Request();
    }

    private static string? SizeText(object? item) =>
        item is DisplayMode size ? size.Width == 0 ? Loc.Get("DontChange") : $"{size.Width} × {size.Height}" : null;

    private static string? RateText(object? item) =>
        item is int rate ? rate == 0 ? Loc.Get("DontChange") : Loc.Format("RefreshRateHz", rate) : null;
}
