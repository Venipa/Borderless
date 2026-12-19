using Borderless.App.Models;
using Borderless.App.Services;

namespace Borderless.Tests;

public class RuleImportTests
{
    private static ProcessRule Rule(string title, bool lockCursor = false) => new() { WindowTitle = title, LockCursor = lockCursor };

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("[1, 2]")]
    [InlineData("""[{"windowTitle": 5}]""")]
    [InlineData("""{"defaults": {}, "startOnStartup": false}""")]
    public void RefusesWhatIsNotARuleList(string json) => Assert.Null(RuleImport.Parse(json));

    [Fact]
    public void SkipsEmptyEntriesAndRepeats()
    {
        var rules = RuleImport.Parse("""
            [null, {}, {"windowTitle": null, "executableName": "  "}, {"windowTitle": "A"}, {"windowTitle": " A "}, {"executableName": "b.exe"}, {"executableName": "B.EXE"}]
            """);
        Assert.Equal(["A", "b.exe"], rules!.Select(r => r.DisplayName));
    }

    [Fact]
    public void FixesValuesTheEditorWouldNotAllow()
    {
        var rules = RuleImport.Parse("""
            [
              {"windowTitle": "A", "matchCondition": 42, "backgroundVolume": -3, "foregroundVolume": 900, "customWidth": -1, "customHeight": -9, "useCustomDimension": true, "isExpandToScreen": true},
              {"windowTitle": "B", "matchCondition": 2, "backgroundVolume": 2, "foregroundVolume": 0},
              {"windowTitle": "C", "backgroundVolume": 101}
            ]
            """)!;
        Assert.Equal(MatchCondition.Both, rules[0].MatchCondition);
        Assert.Equal((0, 100, 0, 0), (rules[0].BackgroundVolume, rules[0].ForegroundVolume, rules[0].CustomWidth, rules[0].CustomHeight));
        Assert.False(rules[0].IsExpandToScreen);
        Assert.Equal((MatchCondition)2, rules[1].MatchCondition);
        Assert.Equal((5, 5), (rules[1].BackgroundVolume, rules[1].ForegroundVolume));
        Assert.Equal(100, rules[2].BackgroundVolume);
        Assert.Null(rules[2].ForegroundVolume);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MergeAddsNewAndKeepsOrReplacesMine(bool replace)
    {
        ProcessRule[] mine = [Rule("A"), Rule("B"), Rule("C")];
        var merged = RuleImport.Merge(mine, [Rule("New"), Rule("B", lockCursor: true)], replace);

        Assert.Equal(["A", "B", "C", "New"], merged.Select(r => r.WindowTitle));
        Assert.Equal(mine.Select(r => r.Id), merged.Take(3).Select(r => r.Id));
        Assert.Equal(replace, merged[1].LockCursor);
        Assert.False(mine[1].LockCursor);
    }

    [Fact]
    public void MergeGivesNewIdsWhenEmptyOrTaken()
    {
        var mine = Rule("A");
        var clash = Rule("Renamed");
        clash.Id = mine.Id;
        var empty = Rule("Empty");
        empty.Id = Guid.Empty;
        var first = Rule("First");
        var sameIdInFile = Rule("Second");
        sameIdInFile.Id = first.Id;

        var merged = RuleImport.Merge([mine], [clash, empty, first, sameIdInFile], replace: true);

        Assert.Equal(5, merged.Select(r => r.Id).Distinct().Count());
        Assert.DoesNotContain(Guid.Empty, merged.Select(r => r.Id));
        Assert.Same(mine, merged[0]);
    }
}
