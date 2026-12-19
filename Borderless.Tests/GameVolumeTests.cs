using Borderless.App.Models;
using Borderless.App.Services;
using Borderless.App.ViewModels;
using Target = Borderless.App.Services.AudioMuteService.AudioTarget;

namespace Borderless.Tests;

public class GameVolumeTests
{
    [Fact]
    public void FrontLevel_UsesRuleLevelWhenSet() =>
        Assert.Equal(0.62f, AudioMuteService.FrontLevel(62, 0.3f));

    [Fact]
    public void FrontLevel_PutsBackLevelReadBeforeLoweringWhenNull() =>
        Assert.Equal(0.3f, AudioMuteService.FrontLevel(null, 0.3f));

    [Fact]
    public void FrontLevel_LeavesLevelWhenNothingWasRead() =>
        Assert.Null(AudioMuteService.FrontLevel(null, null));

    [Theory]
    [InlineData(true, 20, 62, 62)]   // Custom: rule level
    [InlineData(true, 20, null, null)] // Custom, unset: put back
    [InlineData(true, 0, 62, null)]  // Mute ignores a stored front level
    [InlineData(false, 20, 62, null)]
    public void FrontVolume_OnlyInCustomMode(bool mute, int background, int? front, int? expected) =>
        Assert.Equal(expected, RuleEngineService.FrontVolume(new ProcessRule
        {
            MuteInBackground = mute,
            BackgroundVolume = background,
            ForegroundVolume = front,
        }));

    [Theory]
    [InlineData(20, true, 0.20f, 0.40f, true)]    // user turned it up in the mixer
    [InlineData(20, true, 0.20f, 0.204f, false)]  // within the threshold
    [InlineData(20, false, 0.20f, 0.40f, false)]  // new session: set, never learned
    [InlineData(0, true, 0.20f, 0.40f, false)]    // mute: never learned
    public void ShouldLearn(int background, bool known, float set, float current, bool expected) =>
        Assert.Equal(expected, AudioMuteService.ShouldLearn(new Target(background, null), known, set, current));

    [Fact]
    public void ShouldLearn_NeverInFront() =>
        Assert.False(AudioMuteService.ShouldLearn(new Target(null, 62), true, 0.62f, 0.9f));

    [Theory]
    [InlineData(0.403f, 40)]
    [InlineData(0.01f, 5)]
    [InlineData(1f, 100)]
    [InlineData(0.877f, 88)]
    public void LearnedPercent_RoundsAndClamps(float level, int expected) =>
        Assert.Equal(expected, AudioMuteService.LearnedPercent(level));

    [Fact]
    public void LiveLevel_IsOnlyReadInCustomMode_AndOneAtATime()
    {
        var reads = 0;
        var never = new TaskCompletionSource<int?>();
        var editor = new RuleEditorViewModel(new ProcessCatalogService(), new ProcessRule { ExecutableName = "a" }, (_, _) =>
        {
            reads++;
            return never.Task;
        });
        editor.ExecutableName = "ab";
        editor.MuteInBackground = true; // mute
        Assert.Equal(0, reads);

        editor.BackgroundVolume = 20;
        editor.ExecutableName = "abc";
        Assert.Equal(1, reads);
    }

    [Fact]
    public void LoweredAudioStore_RoundTripsEntries()
    {
        var folder = Directory.CreateTempSubdirectory("borderless-tests-");
        try
        {
            var store = new LoweredAudioStore(folder.FullName);
            store.Set(1234, 0.62f, false);
            store.Set(5678, 0.5f, true);
            store.Remove(5678);

            var entry = Assert.Single(new LoweredAudioStore(folder.FullName).Load());
            Assert.Equal(1234, entry.ProcessId);
            Assert.Equal(0.62f, entry.Level);
            Assert.False(entry.Muted);

            store.Remove(1234);
            Assert.Empty(Directory.GetFiles(folder.FullName));
        }
        finally
        {
            folder.Delete(true);
        }
    }

    [Fact]
    public void ClosedWhileLowered_OnlyWhenItWasReallyLowered()
    {
        var kept = AudioMuteService.ClosedWhileLowered("a.exe", new Target(10, null), 0.8f)!;
        Assert.Equal(("a.exe", 0.8f, 0.1f), (kept.App, kept.Level, kept.SetLevel));
        Assert.Null(AudioMuteService.ClosedWhileLowered("a.exe", new Target(null, null), 0.8f)); // in front
        Assert.Null(AudioMuteService.ClosedWhileLowered("a.exe", new Target(0, null), 0.8f));    // muted: the level was not touched
        Assert.Null(AudioMuteService.ClosedWhileLowered("a.exe", new Target(90, null), 0.8f));   // was already quieter
        Assert.Null(AudioMuteService.ClosedWhileLowered("a.exe", new Target(10, null), null));
        Assert.Null(AudioMuteService.ClosedWhileLowered(null, new Target(10, null), 0.8f));
    }

    [Fact]
    public void GameThatClosedTogetherWithBorderless_IsKeptByName()
    {
        var folder = Directory.CreateTempSubdirectory("borderless-tests-");
        try
        {
            // No process has this id, so the game is gone on the next start.
            new LoweredAudioStore(folder.FullName).Set(int.MaxValue, 0.8f, false, "a.exe", 0.1f);
            var next = new LoweredAudioStore(folder.FullName);
            next.RestoreLeftovers((_, _) => Assert.Fail("The process is gone."));
            Assert.Equal((0.8f, 0.1f), (next.FindApp("a.exe")!.Level, next.FindApp("a.exe")!.SetLevel));
        }
        finally
        {
            folder.Delete(true);
        }
    }

    [Fact]
    public void LoweredAudioStore_StoresStartTimeOfRunningProcess()
    {
        var folder = Directory.CreateTempSubdirectory("borderless-tests-");
        try
        {
            var pid = Environment.ProcessId;
            new LoweredAudioStore(folder.FullName).Set(pid, 0.5f, false);
            var entry = Assert.Single(new LoweredAudioStore(folder.FullName).Load());
            Assert.NotNull(entry.ProcessStartTimeUtc);
            Assert.True(LoweredAudioStore.ShouldRestore(entry, LoweredAudioStore.TryGetStartTimeUtc(pid)));
        }
        finally
        {
            folder.Delete(true);
        }
    }

    [Fact]
    public void ShouldRestore_GuardsAgainstReusedProcessIds()
    {
        var start = new DateTime(2026, 12, 18, 20, 0, 0, DateTimeKind.Utc);
        var entry = new LoweredAudioEntry { ProcessId = 42, ProcessStartTimeUtc = start, Level = 0.5f };

        Assert.True(LoweredAudioStore.ShouldRestore(entry, start));
        Assert.False(LoweredAudioStore.ShouldRestore(entry, start.AddSeconds(1)));
        Assert.False(LoweredAudioStore.ShouldRestore(entry, null));
        Assert.False(LoweredAudioStore.ShouldRestore(new LoweredAudioEntry { ProcessId = 42 }, start));
    }
}
