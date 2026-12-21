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

    /// <summary>Set by the shell when the editor closes; the next list mount plays the back transition.</summary>
    internal static bool BackFromEditor;

    private readonly bool _backFromEditor = TakeBackFlag();

    private static bool TakeBackFlag()
    {
        var value = BackFromEditor;
        BackFromEditor = false;
        return value;
    }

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

    // Mute keeps the crossed speaker; a lowered level shows a quiet speaker with its percent.
    private static Node? VolumeFeature(ProcessRule rule)
    {
        if (!rule.MuteInBackground)
        {
            return null;
        }

        if (rule.BackgroundVolume <= 0)
        {
            return Feature(true, Icons.VolumeX, "BadgeMuteBackground");
        }

        return new ToolTip
        {
            Content = string.Format(Loc.Get("BadgeBackgroundVolume"), rule.BackgroundVolume),
            Children = [new Span { Class = "icon-wrap vol-feature", Children = [new Svg(Icons.Speaker1) { Class = "ico-sm feature-icon" }, new Text($"{rule.BackgroundVolume}%") { Class = "vol-feature-text" }] }],
        };
    }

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

    // Staggered row entrance only on a fresh visit; coming back from the editor the whole page animates instead.
    private string RowDelay(int index) => _backFromEditor ? "animation: none" : $"animation-delay: {Math.Min(index, 8) * 30}ms";

    private static Node Tag(SvgDocument icon, string text, string cls) => new Span
    {
        Class = cls,
        Children = [new Svg(icon) { Class = "tag-icon" }, new Text(text) { Class = "tag-text" }],
    };

    // "Active · Chill" for the active profile, the name for a fixed one, nothing for own settings.
    internal static string? ProfileTagText(ProcessRule rule) => Vm.Settings.ProfileFor(rule) is not { } profile
        ? null
        : rule.Profile == ProcessRule.ActiveProfileKey
            ? Loc.Format("ProfileTagActive", AppSettingsViewModel.ProfileName(profile))
            : AppSettingsViewModel.ProfileName(profile);

    private static NodeList RowMenu(ProcessRule rule) =>
    [
        new MenuItem { Header = Loc.Get("EditRuleMenu"), OnClick = _ => Vm.OpenEditEditor(rule) },
        new MenuItem { Header = Loc.Get("DeleteRuleTooltip"), OnClick = _ => Vm.RequestDeleteRule(rule) },
    ];
}
