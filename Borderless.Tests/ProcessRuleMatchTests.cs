using Borderless.App.Models;

namespace Borderless.Tests;

public class ProcessRuleMatchTests
{
    [Theory]
    // Both (default): every filled field must match, empty fields are ignored.
    [InlineData("Game", false, "", MatchCondition.Both, "Game", "any.exe", true)]
    [InlineData("Game", false, "", MatchCondition.Both, "Other", "any.exe", false)]
    [InlineData(" Game ", false, "", MatchCondition.Both, "Game", null, true)]
    [InlineData("", false, "game.exe", MatchCondition.Both, "whatever", "GAME.EXE", true)]
    [InlineData("", false, "game.exe", MatchCondition.Both, "whatever", null, false)]
    [InlineData("Game", false, "game.exe", MatchCondition.Both, "Game", "game.exe", true)]
    [InlineData("Game", false, "game.exe", MatchCondition.Both, "Other", "game.exe", false)]
    [InlineData("", false, @"C:\Games\game.exe", MatchCondition.Both, "x", "game.exe", true)]
    // And: both fields required and both must match.
    [InlineData("Game", false, "", MatchCondition.And, "Game", "game.exe", false)]
    [InlineData("Game", false, "game.exe", MatchCondition.And, "Game", "game.exe", true)]
    [InlineData("Game", false, "game.exe", MatchCondition.And, "Game", "other.exe", false)]
    // Or: either field is enough.
    [InlineData("Game", false, "game.exe", MatchCondition.Or, "Game", "other.exe", true)]
    [InlineData("Game", false, "game.exe", MatchCondition.Or, "Other", "game.exe", true)]
    [InlineData("Game", false, "game.exe", MatchCondition.Or, "Other", "other.exe", false)]
    // Regex titles; an invalid pattern never matches and never throws.
    [InlineData("^Game - \\d+ FPS$", true, "", MatchCondition.Both, "Game - 60 FPS", null, true)]
    [InlineData("^Game$", true, "", MatchCondition.Both, "Game - 60 FPS", null, false)]
    [InlineData("[", true, "", MatchCondition.Both, "[", null, false)]
    // Nothing to match on: never matches.
    [InlineData("", false, "", MatchCondition.Or, "Game", "game.exe", false)]
    public void Matches(string title, bool regex, string exe, MatchCondition condition, string? actualTitle, string? actualExe, bool expected)
    {
        var rule = new ProcessRule
        {
            WindowTitle = title,
            UseTitleRegex = regex,
            ExecutableName = exe,
            MatchCondition = condition,
        };

        Assert.Equal(expected, rule.Matches(actualTitle, actualExe));
    }

    [Theory]
    [InlineData("ELDEN RING", "ELDEN RING™", true)]
    [InlineData("ELDEN RING", "Elden Ring", false)]
    [InlineData("ELDEN RING", "The ELDEN RING", false)]
    public void TitleStartsWith(string title, string actual, bool expected) =>
        Assert.Equal(expected, new ProcessRule { WindowTitle = title, TitleMode = TitleMode.StartsWith }.Matches(actual, "x.exe"));

    [Theory]
    [InlineData("RING", "ELDEN RING™", true)]
    [InlineData("ring", "ELDEN RING™", false)]
    [InlineData("NIGHTREIGN", "ELDEN RING™", false)]
    public void TitleContains(string title, string actual, bool expected) =>
        Assert.Equal(expected, new ProcessRule { WindowTitle = title, TitleMode = TitleMode.Contains }.Matches(actual, "x.exe"));

    [Fact]
    public void OldRegexFlagReadsAsRegexModeAndNewModesSurvive()
    {
        var old = System.Text.Json.JsonSerializer.Deserialize("""[{"windowTitle": "^A", "useTitleRegex": true}]""", Borderless.App.Helpers.AppJson.Default.ListProcessRule)![0];
        Assert.Equal(TitleMode.Regex, old.TitleMode);

        var json = System.Text.Json.JsonSerializer.Serialize([new ProcessRule { WindowTitle = "A", TitleMode = TitleMode.StartsWith }], Borderless.App.Helpers.AppJson.Default.ListProcessRule);
        Assert.Equal(TitleMode.StartsWith, System.Text.Json.JsonSerializer.Deserialize(json, Borderless.App.Helpers.AppJson.Default.ListProcessRule)![0].TitleMode);
    }

    [Fact]
    public void EditorReadsOldAndAsBothAndPickingKeepsTheTitleEmpty()
    {
        var editor = new Borderless.App.ViewModels.RuleEditorViewModel(new Borderless.App.Services.ProcessCatalogService(), new ProcessRule { ExecutableName = "a.exe", WindowTitle = "A", MatchCondition = MatchCondition.And });
        Assert.Equal(MatchCondition.Both, editor.MatchCondition);
        Assert.False(editor.IsDirty);

        editor.WindowTitle = string.Empty;
        editor.SelectProcess(new ProcessSuggestion { WindowTitle = "Game 1.2", ExecutableName = "game.exe", Path = "C:/g/game.exe" });
        Assert.Equal(("game.exe", ""), (editor.ExecutableName, editor.WindowTitle));
    }
}
