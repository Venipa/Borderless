using Borderless.App.Models;
using Borderless.App.Services;
using Change = Borderless.App.Services.AudioMuteService.MixerChange;
using Target = Borderless.App.Services.AudioMuteService.AudioTarget;

namespace Borderless.Tests;

public class VolumeFadeTests
{
    [Theory]
    [InlineData(0.6f, 0.2f)]
    [InlineData(0.2f, 0.6f)]
    [InlineData(1f, 0.05f)]
    public void FadeLevel_HitsBothEnds(float from, float to)
    {
        Assert.Equal(from, AudioMuteService.FadeLevel(from, to, 0), 5);
        Assert.Equal(to, AudioMuteService.FadeLevel(from, to, 1), 5);
        Assert.Equal(to, AudioMuteService.FadeLevel(from, to, 1.5), 5); // a late step never overshoots
    }

    [Fact]
    public void FadeLevel_MidpointIsTheGeometricMean() =>
        Assert.Equal(MathF.Sqrt(0.6f * 0.2f), AudioMuteService.FadeLevel(0.6f, 0.2f, 0.5), 5);

    [Fact]
    public void FadeLevel_EqualDecibelSteps()
    {
        // Every quarter of the time takes the same number of dB off.
        var db = Enumerable.Range(0, 5).Select(i => 20 * Math.Log10(AudioMuteService.FadeLevel(0.8f, 0.1f, i / 4.0))).ToArray();
        for (var i = 1; i < db.Length; i++)
        {
            Assert.Equal(db[1] - db[0], db[i] - db[i - 1], 3);
        }
    }

    [Theory]
    [InlineData(0.6f, 0.2f)]
    [InlineData(0.001f, 0.8f)]
    public void FadeLevel_IsMonotonic(float from, float to)
    {
        var previous = AudioMuteService.FadeLevel(from, to, 0);
        for (var i = 1; i <= 60; i++)
        {
            var level = AudioMuteService.FadeLevel(from, to, i / 60.0);
            Assert.True(from > to ? level <= previous : level >= previous);
            previous = level;
        }
    }

    [Fact]
    public void FadeLevel_ZeroUsesTheSilenceFloor()
    {
        Assert.Equal(AudioMuteService.SilenceFloor, AudioMuteService.FadeLevel(0.5f, 0f, 1), 6);
        Assert.Equal(AudioMuteService.SilenceFloor, AudioMuteService.FadeLevel(0f, 0.5f, 0), 6);
        // -60 dB to -6 dB: halfway is -33 dB.
        Assert.Equal(-33, 20 * Math.Log10(AudioMuteService.FadeLevel(0f, 0.501187f, 0.5)), 1);
    }

    [Fact]
    public void Retarget_StartsFromTheLevelMidFade()
    {
        var mid = AudioMuteService.FadeLevel(0.6f, 0.2f, 0.4);
        Assert.Equal(mid, AudioMuteService.FadeLevel(mid, 0.6f, 0), 6);
        Assert.True(AudioMuteService.FadeLevel(mid, 0.6f, 0.1) > mid);
    }

    [Theory]
    [InlineData(FadeSpeed.Short, 150, 300)]
    [InlineData(FadeSpeed.Medium, 250, 600)]
    [InlineData(FadeSpeed.Long, 400, 1000)]
    public void FadeDurations_PerSpeed(FadeSpeed speed, int toBackground, int toFront)
    {
        var times = AudioMuteService.FadeDurations(speed);
        Assert.Equal(toBackground, AudioMuteService.FadeMs(times, toBackground: true));
        Assert.Equal(toFront, AudioMuteService.FadeMs(times, toBackground: false));
    }

    [Fact]
    public void FadeMs_OffIsInstant() =>
        Assert.Equal(0, AudioMuteService.FadeMs(null, toBackground: true));

    [Fact]
    public void FadeSettings_DefaultOnAndMedium()
    {
        var settings = new AppSettings();
        Assert.True(settings.FadeVolume);
        Assert.Equal(FadeSpeed.Medium, settings.FadeSpeed);
    }

    [Fact]
    public void MixerChange_OwnContextIsIgnored() =>
        Assert.Equal(Change.Ignore, AudioMuteService.OnMixerChange(AudioMuteService.OwnContext, new Target(20, null), 0.2f, 0.45f));

    [Theory]
    [InlineData(20, 0.20f, 0.45f, (int)Change.Learn)]   // lowered, after the fade: learned
    [InlineData(20, 0.31f, 0.45f, (int)Change.Learn)]   // during the fade: compared with the last step
    [InlineData(20, 0.31f, 0.312f, (int)Change.Adopt)]  // within the threshold of the last step
    [InlineData(0, 0.20f, 0.45f, (int)Change.Adopt)]    // mute: never learned
    public void MixerChange_FromTheMixer(int background, float set, float current, int expected) =>
        Assert.Equal((Change)expected, AudioMuteService.OnMixerChange(Guid.Empty, new Target(background, null), set, current));

    [Fact]
    public void MixerChange_InFrontIsAdopted() =>
        Assert.Equal(Change.Adopt, AudioMuteService.OnMixerChange(Guid.NewGuid(), new Target(null, 60), 0.6f, 0.9f));
}
