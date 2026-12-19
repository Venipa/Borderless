using Borderless.App.Localization;
using Borderless.App.Models;
using Borderless.App.Native;
using Borderless.App.Views;

namespace Borderless.Tests;

public class RuleScreenTests
{
    private static readonly MonitorEntry One = new("a", 1, true, default, default);
    private static readonly MonitorEntry Two = new("b", 2, false, default, default);
    private static readonly DisplayMode Wanted = new(1920, 1080, 144);

    [Fact]
    public void SaysWhatIsSet()
    {
        Assert.Equal((Loc.Get("ScreenUnchanged"), false), RuleScreen.Summary([One, Two], "", DisplayMode.Unchanged, "ResolutionChooseMonitor"));
        Assert.Equal(($"{Loc.Get("MonitorLabel")} 2", false), RuleScreen.Summary([One, Two], "b", DisplayMode.Unchanged, null));

        var (text, problem) = RuleScreen.Summary([One, Two], "a", Wanted, "ResolutionTested");
        Assert.Equal($"{Loc.Get("MonitorLabel")} 1 · 1920 × 1080 · {Loc.Format("RefreshRateHz", 144)}", text);
        Assert.False(problem);
    }

    [Theory]
    [InlineData("a", "ResolutionUntested")]
    [InlineData("a", "ResolutionNotOffered")]
    [InlineData("a", "ResolutionRefused")]
    [InlineData("", "ResolutionChooseMonitor")]
    [InlineData("gone", null)]
    public void ClosedRowShowsProblems(string monitorId, string? hint) =>
        Assert.True(RuleScreen.Summary([One, Two], monitorId, Wanted, hint).IsProblem);

    [Fact]
    public void OneMonitorHasNoMap_UnlessTheChosenOneIsMissing()
    {
        Assert.False(RuleScreen.ShowsMap([One], ""));
        Assert.False(RuleScreen.ShowsMap([One], "a"));
        Assert.True(RuleScreen.ShowsMap([One], "b"));
        Assert.Equal((Loc.Get("ResolutionUnchanged"), false), RuleScreen.Summary([One], "a", DisplayMode.Unchanged, null));
    }
}
