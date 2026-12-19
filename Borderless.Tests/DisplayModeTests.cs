using System.Text.Json;
using Borderless.App.Helpers;
using Borderless.App.Models;
using Borderless.App.Native;
using Borderless.App.Services;
using Borderless.App.ViewModels;

namespace Borderless.Tests;

public sealed class DisplayModeTests : IDisposable
{
    private static readonly DisplayMode Desktop = new(2560, 1440, 144);
    private static readonly DisplayMode Small = new(1920, 1080, 144);
    private static readonly DisplayMode Slow = new(1920, 1080, 60);
    private static readonly List<DisplayMode> Listed = [Desktop, new(2560, 1440, 60), Small, new(1920, 1080, 120), Slow, new(1280, 720, 75), new(1280, 720, 60)];

    private readonly string _folder = Directory.CreateTempSubdirectory("borderless-tests").FullName;
    private readonly FakeDisplays _displays = new();
    private readonly DisplayModeService _service;

    public DisplayModeTests() => _service = Start();

    public void Dispose()
    {
        _service.Dispose();
        Directory.Delete(_folder, true);
    }

    /// <summary>A start of the app: reads the crash file again.</summary>
    private DisplayModeService Start() => new(_displays, new FrontStateFile(_folder))
    {
        Tested = [new TestedMode("MON", Small), new TestedMode("mon", new(1280, 720, 60)), new TestedMode("other", Slow)]
    };

    private static ProcessRule Rule(int width, int height, int rate = 0) => new() { MonitorId = "mon", Resolution = new(width, height, rate) };

    private void Tick(long now, ProcessRule[] rules, params ProcessRule[] running) =>
        _service.Sync(rules, running.Select(r => r.Id).ToHashSet(), now);

    private bool OnDisk => File.Exists(Path.Combine(_folder, "front-state.json"));

    [Theory]
    [InlineData(1920, 1080, 60, 1920, 1080, 60)]
    [InlineData(1920, 1080, 0, 1920, 1080, 144)]
    [InlineData(0, 0, 60, 2560, 1440, 60)]
    [InlineData(1280, 720, 0, 1280, 720, 75)]
    public void FillsInWhatTheRuleDoesNotChange(int width, int height, int rate, int setWidth, int setHeight, int setRate) =>
        Assert.Equal(new DisplayMode(setWidth, setHeight, setRate), DisplayModeService.Resolve(new(width, height, rate), Desktop, Listed));

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(2560, 1440, 0)]
    [InlineData(0, 0, 144)]
    [InlineData(2560, 1440, 144)]
    [InlineData(1920, 1080, 75)]
    [InlineData(0, 0, 75)]
    [InlineData(800, 600, 0)]
    public void NothingToChangeOrNotListedIsNoMode(int width, int height, int rate) =>
        Assert.Null(DisplayModeService.Resolve(new(width, height, rate), Desktop, Listed));

    [Fact]
    public void LowestRateWhenNoneIsBelowTheCurrentOne() =>
        Assert.Equal(new DisplayMode(1280, 720, 60), DisplayModeService.Resolve(new(1280, 720, 0), new(2560, 1440, 30), Listed));

    [Fact]
    public void UsesTheOnlyMonitorWhenNoneIsChosen()
    {
        MonitorEntry one = new("a", 1, true, default, default), two = new("b", 2, false, default, default);
        Assert.Same(one, DisplayModeService.FindMonitor("", [one]));
        Assert.Null(DisplayModeService.FindMonitor("", [one, two]));
        Assert.Same(two, DisplayModeService.FindMonitor("B", [one, two]));
        Assert.Null(DisplayModeService.FindMonitor("c", [one]));
    }

    [Fact]
    public void SwitchesWhileTheGameRunsAndNotesItFirst()
    {
        var rule = Rule(1920, 1080);
        _displays.OnSet = () => Assert.True(OnDisk);
        Tick(0, [rule], rule);
        Assert.Equal(Small, _displays.Mode);
        Tick(1000, [rule], rule);

        // Desktop is the mode saved in Windows, so the device is reset instead of set.
        Tick(2000, [rule]);
        Tick(6000, [rule]);
        Assert.Equal([Small, null], _displays.Calls);
        Assert.Equal(Desktop, _displays.Mode);
        Assert.False(OnDisk);
    }

    [Fact]
    public void SetsThePreviousModeWhenItIsNotTheSavedOne()
    {
        _displays.Mode = new(2560, 1440, 60);
        var rule = Rule(1280, 720);
        Tick(0, [rule], rule);
        Tick(1, []);
        Assert.Equal([new(1280, 720, 60), new(2560, 1440, 60)], _displays.Calls);
    }

    [Fact]
    public void ChangesBackOnlyAfterTheWindowWasGoneForThreeSeconds()
    {
        var rule = Rule(1920, 1080);
        Tick(0, [rule], rule);
        Tick(1000, [rule]);
        Tick(3999, [rule]);
        Tick(4000, [rule], rule);
        Tick(5000, [rule]);
        Tick(7999, [rule]);
        Assert.Equal([Small], _displays.Calls);
        Tick(8000, [rule]);
        Assert.Equal(Desktop, _displays.Mode);
    }

    [Fact]
    public void UntestedModeIsNeverUsedUntilItIsKept()
    {
        var rule = Rule(1920, 1080, 60);
        Tick(0, [rule], rule);
        Tick(1000, [rule], rule);
        Assert.Empty(_displays.Calls);

        Assert.True(_service.StartTest("mon", rule.Resolution));
        Tick(2000, [rule], rule);
        Assert.Equal(new TestedMode("mon", Slow), _service.EndTest(keep: true));
        Assert.Equal([Slow, null], _displays.Calls);

        _service.Tested = [.. _service.Tested, new TestedMode("mon", Slow)];
        Tick(3000, [rule], rule);
        Assert.Equal(Slow, _displays.Mode);
    }

    [Fact]
    public void DifferentNormalRateNeedsItsOwnTest()
    {
        _displays.Mode = new(2560, 1440, 60);
        var rule = Rule(1920, 1080);
        Tick(0, [rule], rule);
        Assert.Empty(_displays.Calls);
    }

    [Fact]
    public void ModeChosenMeanwhileStays()
    {
        var rule = Rule(1920, 1080);
        Tick(0, [rule], rule);
        _displays.Mode = new(1920, 1080, 120);
        Tick(1000, [rule], rule);
        Tick(2000, []);
        Assert.Equal([Small], _displays.Calls);
        Assert.False(OnDisk);
    }

    [Fact]
    public void FirstGameKeepsTheMonitorUntilItCloses()
    {
        ProcessRule first = Rule(1920, 1080), second = Rule(1280, 720, 60);
        Tick(0, [second, first], first);
        Tick(1000, [second, first], first, second);
        Assert.Equal([Small], _displays.Calls);
        Tick(2000, [second, first], second);
        Tick(5000, [second, first], second);
        Assert.Equal([Small, null, new(1280, 720, 60)], _displays.Calls);
    }

    [Fact]
    public void RefusedModeIsTriedOncePerRun()
    {
        _displays.Refuse = true;
        var rule = Rule(1920, 1080);
        Tick(0, [rule], rule);
        Tick(1000, [rule], rule);
        Assert.Single(_displays.Calls);
        Assert.False(OnDisk);
        Tick(2000, [rule]);
        Tick(5000, [rule]);
        Tick(6000, [rule], rule);
        Assert.Equal(2, _displays.Calls.Count);
    }

    [Fact]
    public void FailedChangeBackKeepsItsEntryUntilItWorks()
    {
        var rule = Rule(1920, 1080);
        Tick(0, [rule], rule);
        _displays.Refuse = true;
        _service.Release();
        Assert.True(OnDisk);
        Tick(1000, [rule], rule);
        Assert.Equal(Small, _displays.Mode);

        _displays.Refuse = false;
        _service.RestoreLeftovers();
        Assert.Equal(Desktop, _displays.Mode);
        Assert.False(OnDisk);
    }

    [Fact]
    public void EditedRuleTakesEffectWithoutARestart()
    {
        var rule = Rule(1920, 1080);
        Tick(0, [rule], rule);

        // The same mode, spelled out: nothing moves.
        rule.RefreshRate = 144;
        Tick(1000, [rule], rule);
        Assert.Equal([Small], _displays.Calls);

        rule.Resolution = new(1280, 720, 60);
        Tick(2000, [rule], rule);
        Assert.Equal(new(1280, 720, 60), _displays.Mode);

        rule.Resolution = Slow;
        Tick(3000, [rule], rule);
        Assert.Equal(Desktop, _displays.Mode);

        rule.Resolution = Small;
        Tick(4000, [rule], rule);
        Assert.Equal(Small, _displays.Mode);

        rule.Resolution = DisplayMode.Unchanged;
        Tick(5000, [rule], rule);
        Assert.Equal(Desktop, _displays.Mode);
    }

    [Fact]
    public void CrashIsPutBackOnTheNextStart()
    {
        var rule = Rule(1920, 1080);
        Tick(0, [rule], rule);

        // The monitor is unplugged on the first start after it.
        _displays.Connected = false;
        using var next = Start();
        next.RestoreLeftovers();
        Assert.True(OnDisk);

        _displays.Connected = true;
        next.RestoreLeftovers();
        Assert.Equal(Desktop, _displays.Mode);
        Assert.False(OnDisk);
    }

    [Fact]
    public void CrashFileKeepsBothServicesEntries()
    {
        var file = new FrontStateFile(_folder);
        var plan = new PlanSwitch(Guid.NewGuid(), Guid.NewGuid());
        var display = new DisplaySwitch("mon", Desktop, Small);
        file.Update(s => s.Plan = plan);
        file.Update(s => s.Displays = [display]);

        var read = new FrontStateFile(_folder);
        Assert.Equal(plan, read.State.Plan);
        Assert.Equal([display], read.State.Displays);
        read.Update(s => s.Displays = []);
        Assert.True(OnDisk);
        read.Update(s => s.Plan = null);
        Assert.False(OnDisk);
    }

    [Fact]
    public void RateReportedOneOffIsStillOurs()
    {
        _displays.Reports = mode => mode == Small ? Small with { Rate = 143 } : mode;
        var rule = Rule(1920, 1080);
        Tick(0, [rule], rule);
        Assert.Equal(143, _displays.Mode.Rate);
        Tick(1000, []);
        Assert.Equal(Desktop, _displays.Mode);
    }

    [Fact]
    public void TestChangesBackAndLeavesAMonitorInUseAlone()
    {
        Assert.False(_service.StartTest("mon", new(2560, 1440, 0)));
        Assert.True(_service.StartTest("mon", Slow));
        Assert.False(_service.StartTest("mon", Small));
        Assert.Null(_service.EndTest(keep: false));
        Assert.Equal(Desktop, _displays.Mode);
        // Too late: the time was up.
        Assert.Null(_service.EndTest(keep: true));

        var rule = Rule(1920, 1080);
        Tick(0, [rule], rule);
        Assert.False(_service.StartTest("mon", Slow));
    }

    [Fact]
    public void ImportFixesBadModesAndKeepsTheFile()
    {
        var rules = RuleImport.Parse("""
            [
              {"windowTitle": "A", "resolutionWidth": 1920, "resolutionHeight": 1080, "refreshRate": 144},
              {"windowTitle": "B", "resolutionWidth": -5, "resolutionHeight": 1080, "refreshRate": 1},
              {"windowTitle": "C", "resolutionWidth": 99999999999, "resolutionHeight": "x", "refreshRate": 59.94},
              {"windowTitle": "D", "resolutionWidth": {"a": [1]}, "resolutionHeight": null, "refreshRate": 5000},
              {"windowTitle": "E"}
            ]
            """)!;
        Assert.Equal([Small, DisplayMode.Unchanged, DisplayMode.Unchanged, DisplayMode.Unchanged, DisplayMode.Unchanged], rules.Select(r => r.Resolution));
    }

    [Fact]
    public void SettingsKeepTestedModesAndOldFilesHaveNone()
    {
        var json = JsonSerializer.Serialize(new AppSettings { TestedModes = [new TestedMode("mon", Small)] }, AppJson.Default.AppSettings);
        Assert.Equal([new TestedMode("mon", Small)], JsonSerializer.Deserialize(json, AppJson.Default.AppSettings)!.TestedModes);
        Assert.Empty(JsonSerializer.Deserialize("{}", AppJson.Default.AppSettings)!.TestedModes);
    }

    [Fact]
    public void EditorKeepsTheMode()
    {
        var rule = new ProcessRule { WindowTitle = "A", Resolution = Small };
        var editor = new RuleEditorViewModel(new ProcessCatalogService(), rule);
        Assert.False(editor.IsDirty);
        Assert.True(editor.TryBuild(out var built));
        Assert.Equal(Small, built!.Resolution);
        editor.Resolution = Slow;
        Assert.True(editor.IsDirty);
    }

    private sealed class FakeDisplays : IDisplays
    {
        private static readonly MonitorEntry Monitor = new("mon", 1, true, default, default);

        public DisplayMode Mode { get; set; } = Desktop;

        public bool Connected { get; set; } = true;

        public bool Refuse { get; set; }

        public Action? OnSet { get; set; }

        public Func<DisplayMode, DisplayMode> Reports { get; set; } = mode => mode;

        public List<DisplayMode?> Calls { get; } = [];

        public List<MonitorEntry> Monitors() => Connected ? [Monitor] : [];

        public List<DisplayMode> Modes(MonitorEntry monitor) => Listed;

        public DisplayMode? Current(MonitorEntry monitor) => Mode;

        public DisplayMode? Saved(MonitorEntry monitor) => Desktop;

        public bool Set(MonitorEntry monitor, DisplayMode? mode)
        {
            OnSet?.Invoke();
            Calls.Add(mode);
            if (!Refuse)
            {
                Mode = Reports(mode ?? Desktop);
            }

            return !Refuse;
        }
    }
}
