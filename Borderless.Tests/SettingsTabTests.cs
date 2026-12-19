using System.Text.Json;
using Borderless.App.Helpers;
using Borderless.App.Models;

namespace Borderless.Tests;

public class SettingsTabTests
{
    [Theory]
    [InlineData("{}", SettingsTab.General)] // a file from before the tabs
    [InlineData("""{"settingsTab":"Audio"}""", SettingsTab.Audio)]
    [InlineData("""{"settingsTab":"Gone"}""", SettingsTab.General)]
    [InlineData("""{"settingsTab":"3"}""", SettingsTab.General)]
    [InlineData("""{"settingsTab":null}""", SettingsTab.General)]
    public void SavedTab_LoadsByName(string json, SettingsTab expected) =>
        Assert.Equal(expected, AppSettings.ParseTab(JsonSerializer.Deserialize(json, AppJson.Default.AppSettings)!.SettingsTab));

    [Fact]
    public void Tab_IsSavedAsItsName() =>
        Assert.Contains("\"settingsTab\": \"Rules\"", JsonSerializer.Serialize(new AppSettings { SettingsTab = nameof(SettingsTab.Rules) }, AppJson.Default.AppSettings));
}
