using System.Text.Json;
using Borderless.App.Helpers;
using Borderless.App.Models;
using Borderless.App.Native;
using Borderless.App.Services;
using Borderless.App.ViewModels;

namespace Borderless.Tests;

public class ProfileTests
{
    [Fact]
    public void FollowingRuleTakesTheProfileOptionsButKeepsItsOwnSize()
    {
        var profile = new RuleDefaults
        {
            IsBorderless = false, IsAlwaysOnTop = true, IsExpandToScreen = true, LockCursor = true,
            MuteInBackground = true, BackgroundVolume = 20, Priority = GamePriority.High, PowerPlan = "p",
        };
        var rule = new ProcessRule { WindowTitle = "A", UseCustomDimension = true, CustomWidth = 800, MonitorId = "mon" };

        Assert.False(profile.SameOptions(rule));
        profile.CopyTo(rule);

        Assert.True(profile.SameOptions(rule));
        Assert.Equal((false, true, true, 20, GamePriority.High, "p"), (rule.IsBorderless, rule.IsAlwaysOnTop, rule.LockCursor, rule.BackgroundVolume, rule.Priority, rule.PowerPlan));
        // A custom size wins over the profile's Max size; monitor and size stay the rule's.
        Assert.Equal((false, true, 800, "mon"), (rule.IsExpandToScreen, rule.UseCustomDimension, rule.CustomWidth, rule.MonitorId));
    }

    [Fact]
    public void SettingsFromBeforeProfilesKeepTheirDefaults()
    {
        var settings = JsonSerializer.Deserialize("""{"defaults": {"isBorderless": false, "lockCursor": true}}""", AppJson.Default.AppSettings)!;
        Assert.Null(settings.Profiles);
        Assert.Equal((false, true), (settings.Defaults.IsBorderless, settings.Defaults.LockCursor));

        var rule = JsonSerializer.Deserialize("""[{"windowTitle": "A"}]""", AppJson.Default.ListProcessRule)![0];
        Assert.Equal("", rule.Profile);
    }
}
