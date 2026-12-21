using System.Text.Json;
using Borderless.App.Helpers;
using Borderless.App.Models;
using Borderless.App.Native;
using Borderless.App.Services;
using Borderless.App.ViewModels;

namespace Borderless.Tests;

public class FrontEffectsTests
{
    private static readonly Guid Mine = Guid.NewGuid();
    private static readonly Guid GameA = Guid.NewGuid();
    private static readonly Guid GameB = Guid.NewGuid();
    private static readonly Guid Other = Guid.NewGuid();

    /// <summary>Runs a chain of switches against a pretend active plan.</summary>
    private static (Guid Active, PlanSwitch? Left) Run(Guid active, params Guid?[] wanted)
    {
        PlanSwitch? last = null;
        foreach (var plan in wanted)
        {
            var (activate, next) = FrontEffectsService.NextPlan(last, active, plan);
            active = activate ?? active;
            last = next;
        }

        return (active, last);
    }

    [Fact]
    public void PlanComesBackAfterOneGame() => Assert.Equal((Mine, null), Run(Mine, GameA, null));

    [Fact]
    public void TwoGamesInARowEndAtTheOriginalPlan()
    {
        Assert.Equal((GameB, new PlanSwitch(Mine, GameB)), Run(Mine, GameA, GameB));
        Assert.Equal((Mine, null), Run(Mine, GameA, GameB, null));
        Assert.Equal((Mine, null), Run(Mine, GameA, GameB, GameA, null));
    }

    [Fact]
    public void PlanThatIsAlreadyActiveIsNotRemembered() => Assert.Equal((Mine, null), Run(Mine, Mine));

    [Fact]
    public void PlanAnotherProgramChoseIsKept()
    {
        var last = new PlanSwitch(Mine, GameA);
        Assert.Equal((null, null), FrontEffectsService.NextPlan(last, Other, null));
        // And it is the one to come back to after the next game.
        Assert.Equal((GameB, new PlanSwitch(Other, GameB)), FrontEffectsService.NextPlan(last, Other, GameB));
    }

    [Theory]
    [InlineData(NativeMethods.HighPriorityClass, true)]
    [InlineData(NativeMethods.AboveNormalPriorityClass, false)]
    [InlineData(0u, false)]
    public void PriorityIsOnlyPutBackWhileItIsOurs(uint current, bool expected) =>
        Assert.Equal(expected, FrontEffectsService.StillOurs(NativeMethods.HighPriorityClass, current));

    [Theory]
    [InlineData(GamePriority.Unchanged, null)]
    [InlineData(GamePriority.BelowNormal, 0x4000u)]
    [InlineData(GamePriority.AboveNormal, 0x8000u)]
    [InlineData(GamePriority.High, 0x80u)]
    [InlineData((GamePriority)9, null)]
    public void PriorityNeverGoesAboveHigh(GamePriority priority, uint? expected) =>
        Assert.Equal(expected, FrontEffectsService.PriorityClass(priority));

    [Fact]
    public void LowersListedAppsExceptTheGameAndAppsWithTheirOwnVolume()
    {
        string[] listed = ["Spotify.exe", "brave.exe", "Game.exe"];
        var apps = LowerApps.For(listed, 30, "game.EXE", ["BRAVE.exe", null])!;
        Assert.Equal(["Spotify.exe"], apps.Names);
        Assert.Contains("SPOTIFY.EXE", apps.Names);
        Assert.Null(LowerApps.For(["game.exe"], 30, "Game.exe", []));
        Assert.Null(LowerApps.For([], 30, null, []));
    }

    [Fact]
    public void SameAppsAreNotAppliedAgain()
    {
        var a = LowerApps.For(["a.exe", "b.exe"], 30, null, []);
        Assert.True(LowerApps.Same(a, LowerApps.For(["B.exe", "A.exe"], 30, null, [])));
        Assert.False(LowerApps.Same(a, LowerApps.For(["a.exe", "b.exe"], 40, null, [])));
        Assert.False(LowerApps.Same(a, null));
        Assert.True(LowerApps.Same(null, null));
    }

    [Fact]
    public void AppThatClosedWhileLoweredGetsItsLevelBackUnlessItWasChanged()
    {
        var lowered = new LoweredAudioEntry { App = "a.exe", Level = 0.8f, SetLevel = 0.3f };
        Assert.Equal(0.8f, AudioMuteService.LevelBefore(lowered, 0.3f));
        Assert.Equal(0.5f, AudioMuteService.LevelBefore(lowered, 0.5f));
        Assert.Equal(0.3f, AudioMuteService.LevelBefore(null, 0.3f));
    }

    [Fact]
    public void LoweredAppsSurviveARestartUntilTheyAreRemoved()
    {
        var folder = Directory.CreateTempSubdirectory("borderless-tests").FullName;
        try
        {
            new LoweredAudioStore(folder).SetApp("a.exe", 0.8f, 0.3f);

            var next = new LoweredAudioStore(folder);
            next.RestoreLeftovers((_, _) => Assert.Fail("An app is not restored by process id."));
            Assert.Equal((0.8f, 0.3f), (next.FindApp("A.EXE")!.Level, next.FindApp("a.exe")!.SetLevel));
            Assert.Single(next.Load());

            next.RemoveApp("a.exe");
            Assert.Empty(new LoweredAudioStore(folder).Load());
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void FindsMonitorByItsPathAndNotWhenItIsGone()
    {
        var left = new MonitorEntry(@"\\?\DISPLAY#AAA#1", 2, false, default, default);
        var right = new MonitorEntry(@"\\?\DISPLAY#BBB#2", 1, true, default, default);
        MonitorEntry[] monitors = [right, left];
        Assert.Same(left, Monitors.Find(monitors, @"\\?\display#aaa#1"));
        Assert.Null(Monitors.Find(monitors, @"\\?\DISPLAY#CCC#3"));
        Assert.Null(Monitors.Find(monitors, ""));
        Assert.Null(Monitors.Find(monitors, null));
    }

    [Fact]
    public void BoundsCountFromTheChosenMonitor()
    {
        var monitor = new NativeMethods.Rect { Left = -2560, Top = -2, Right = 0, Bottom = 1438 };
        var max = new ProcessRule { IsExpandToScreen = true };
        Assert.Equal(monitor, WindowStyleService.TargetRect(max, monitor, true));

        var custom = new ProcessRule { UseCustomDimension = true, CustomX = 100, CustomY = 50, CustomWidth = 800 };
        Assert.Equal(new NativeMethods.Rect { Left = -2460, Top = 48, Right = -1660, Bottom = 1488 }, WindowStyleService.TargetRect(custom, monitor, true));
        Assert.Equal(new NativeMethods.Rect { Left = 100, Top = 50, Right = 900, Bottom = 1490 }, WindowStyleService.TargetRect(custom, monitor, false));
    }

    [Fact]
    public void ImportFixesBadValues()
    {
        var rules = RuleImport.Parse($$"""
            [
              {"windowTitle": "A", "priority": 42, "powerPlan": "not a guid", "monitorId": "{{new string('x', 129)}}"},
              {"windowTitle": "B", "priority": 3, "powerPlan": "{{Mine:B}}", "monitorId": " mon "},
              {"windowTitle": "C", "powerPlan": null, "monitorId": null}
            ]
            """)!;
        Assert.Equal((GamePriority.Unchanged, "", ""), (rules[0].Priority, rules[0].PowerPlan, rules[0].MonitorId));
        Assert.Equal((GamePriority.High, Mine.ToString(), "mon"), (rules[1].Priority, rules[1].PowerPlan, rules[1].MonitorId));
        Assert.Equal(("", ""), (rules[2].PowerPlan, rules[2].MonitorId));
    }

    [Fact]
    public void OldFilesKeepTodaysBehaviour()
    {
        var rule = JsonSerializer.Deserialize("""[{"windowTitle": "A"}]""", AppJson.Default.ListProcessRule)![0];
        Assert.Equal(("", false, false, GamePriority.Unchanged, ""), (rule.MonitorId, rule.HideTaskbar, rule.LowerOtherApps, rule.Priority, rule.PowerPlan));
        var settings = JsonSerializer.Deserialize("""{"defaults": {}}""", AppJson.Default.AppSettings)!;
        Assert.Empty(settings.LowerApps);
        Assert.Equal(30, settings.LowerAppsLevel);
        Assert.Equal((false, false, GamePriority.Unchanged, ""), (settings.Defaults.HideTaskbar, settings.Defaults.LowerOtherApps, settings.Defaults.Priority, settings.Defaults.PowerPlan));
    }

    [Fact]
    public void EditorKeepsAndComparesTheNewFields()
    {
        var rule = new ProcessRule
        {
            WindowTitle = "A", UseTitleRegex = true, ExecutableName = "a.exe", MatchCondition = MatchCondition.Or, IsEnabled = false,
            IsBorderless = false, IsAlwaysOnTop = true, IsExpandToScreen = false, UseCustomDimension = true,
            CustomX = 1, CustomY = 2, CustomWidth = 3, CustomHeight = 4,
            MonitorId = "mon", ResolutionWidth = 5, ResolutionHeight = 6, RefreshRate = 7,
            HideTaskbar = true, LowerOtherApps = true, Priority = GamePriority.High, PowerPlan = Mine.ToString(),
            MuteInBackground = true, BackgroundVolume = 8, ForegroundVolume = 9,
            LockCursor = true, HideCursor = true, RemoveGameMenus = true, Profile = ProcessRule.ActiveProfileKey
        };

        // A saved option that is missing above would be lost by the editor without failing this test.
        var plain = JsonSerializer.SerializeToNode(new ProcessRule(), AppJson.Default.ProcessRule)!.AsObject();
        var filled = JsonSerializer.SerializeToNode(rule, AppJson.Default.ProcessRule)!.AsObject();
        Assert.Empty(filled.Where(p => p.Value?.ToJsonString() == plain[p.Key]?.ToJsonString()).Select(p => p.Key));

        var editor = new RuleEditorViewModel(new ProcessCatalogService(), rule);
        Assert.False(editor.IsDirty);
        Assert.True(editor.TryBuild(out var built));
        Assert.Equal(JsonSerializer.Serialize([rule], AppJson.Default.ListProcessRule), JsonSerializer.Serialize([built!], AppJson.Default.ListProcessRule));

        Action[] edits = [() => editor.MonitorId = "", () => editor.HideTaskbar = false, () => editor.LowerOtherApps = false, () => editor.Priority = default, () => editor.PowerPlan = ""];
        Action[] undo = [() => editor.MonitorId = "mon", () => editor.HideTaskbar = true, () => editor.LowerOtherApps = true, () => editor.Priority = GamePriority.High, () => editor.PowerPlan = rule.PowerPlan];
        for (var i = 0; i < edits.Length; i++)
        {
            edits[i]();
            Assert.True(editor.IsDirty);
            undo[i]();
            Assert.False(editor.IsDirty);
        }
    }
}
