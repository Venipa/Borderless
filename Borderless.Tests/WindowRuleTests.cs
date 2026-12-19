using Borderless.App.Models;
using Borderless.App.Services;

namespace Borderless.Tests;

public class WindowRuleTests
{
    [Theory]
    [InlineData("Shell_TrayWnd", "explorer.exe", true)]
    [InlineData("Progman", "explorer.exe", true)]
    [InlineData("WorkerW", "explorer.exe", true)]
    [InlineData("TopLevelWindowForOverflowXamlIsland", "explorer.exe", true)]
    [InlineData("XamlExplorerHostIslandWindow", "explorer.exe", true)]
    [InlineData("Windows.UI.Core.CoreWindow", "StartMenuExperienceHost.exe", true)]
    // A folder window and a store app are normal windows.
    [InlineData("CabinetWClass", "explorer.exe", false)]
    [InlineData("ApplicationFrameWindow", "ApplicationFrameHost.exe", false)]
    [InlineData("UnityWndClass", "game.exe", false)]
    [InlineData("UnityWndClass", "", false)]
    public void ShellWindows(string className, string exe, bool expected) =>
        Assert.Equal(expected, RuleEngineService.IsShellWindow(className, exe));

    [Fact]
    public void FindRulePrefersTheFirstEnabledMatch()
    {
        var disabled = new ProcessRule { WindowTitle = "Game", IsEnabled = false };
        var byExe = new ProcessRule { ExecutableName = "game.exe" };
        var later = new ProcessRule { WindowTitle = "Game" };

        Assert.Same(byExe, RuleEngineService.FindRule([disabled, byExe, later], "Game", "game.exe"));
        Assert.Same(disabled, RuleEngineService.FindRule([disabled, byExe], "Game", "other.exe"));
        Assert.Null(RuleEngineService.FindRule([disabled, byExe], "Other", null));
    }
}
