using AwAUI.Svg;
using AwAUI.UI;
using Borderless.App.Models;
using Borderless.App.ViewModels;
using Borderless.App.Localization;
using AwAUI.Controls;

namespace Borderless.App.Views;

public partial class RulesPage
{
    private static readonly Node SearchIcon = new Svg(Icons.Search) { Class = "ico search-icon" };

    private readonly SmoothWheel _wheel = new();

    private IDisposable? _refresh;

    private static MainViewModel Vm => BorderlessApp.MainViewModel;

    protected override void OnMount() => _refresh = UiRefresh.Subscribe(Invalidate);

    protected override void OnUnmount() => _refresh?.Dispose();

    private static Node? ClearButton() =>
        string.IsNullOrEmpty(Vm.RulesSearchText)
            ? null
            : new AwAUI.Controls.Button
            {
                Class = "icon-btn",
                AriaLabel = Loc.Get("ClearSearchTooltip"),
                OnClick = _ => Vm.ClearRulesSearchCommand.Execute(null),
                Children = [new Svg(Icons.X) { Class = "ico-sm" }],
            };

    private static Node? Feature(bool on, SvgDocument icon, string tooltipKey) =>
        on
            ? new ToolTip { Content = Loc.Get(tooltipKey), Children = [new Span { Class = "icon-wrap", Children = [new Svg(icon) { Class = "ico-sm feature-icon" }] }] }
            : null;

    private static string StatusTooltip(RuleLiveStatus status) => status switch
    {
        RuleLiveStatus.Active => Loc.Get("RuleStatusActive"),
        RuleLiveStatus.Error => Loc.Get("RuleStatusError"),
        _ => Loc.Get("RuleStatusIdle"),
    };

    // idle gray / active green / error red.
    private static string StatusStyle(RuleLiveStatus status) => status switch
    {
        RuleLiveStatus.Active => "background-color: #16C60A",
        RuleLiveStatus.Error => "background-color: #E81123",
        _ => "background-color: #8A8A8A",
    };

    // Running rules (matched process, incl. failing ones) first; empty groups are hidden.
    private static IEnumerable<(string Key, List<ProcessRule> Rules)> Groups()
    {
        var rules = Vm.FilteredRules.ToList();
        var active = rules.Where(r => r.IsEnabled && r.LiveStatus != RuleLiveStatus.Idle).ToList();
        var inactive = rules.Except(active).ToList();
        if (active.Count > 0)
        {
            yield return ("RulesGroupActive", active);
        }

        if (inactive.Count > 0)
        {
            yield return ("RulesGroupInactive", inactive);
        }
    }

    // Staggered entrance: 30ms per row, capped so long lists don't trail.
    private static string RowDelay(int index) => $"animation-delay: {Math.Min(index, 8) * 30}ms";

    private static string Dash(string? value) => string.IsNullOrWhiteSpace(value) ? "—" : value;

    private static void DeleteRule(PointerEvent e, ProcessRule rule)
    {
        e.StopPropagation();
        Vm.DeleteRuleCommand.Execute(rule);
    }
}
