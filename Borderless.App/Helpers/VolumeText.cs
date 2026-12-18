using Borderless.App.Localization;

namespace Borderless.App.Helpers;

public static class VolumeText
{
    /// <summary>Slider value to the stored 5% step.</summary>
    public static int Snap(double value) => Math.Clamp((int)Math.Round(value / 5) * 5, 0, 100);

    public static string Of(int percent) => percent == 0 ? Loc.Get("VolumeMute") : $"{percent}%";
}
