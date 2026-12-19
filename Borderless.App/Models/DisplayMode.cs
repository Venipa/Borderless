namespace Borderless.App.Models;

/// <summary>A resolution and refresh rate. In a rule, a part that is 0 is not changed.</summary>
public sealed record DisplayMode(int Width, int Height, int Rate)
{
    public static readonly DisplayMode Unchanged = new(0, 0, 0);

    public bool SameSize(DisplayMode other) => Width == other.Width && Height == other.Height;
}

/// <summary>A mode the user kept after a test on that monitor. In settings.json, so an imported rule can't bring its own approval.</summary>
public sealed record TestedMode(string MonitorId, DisplayMode Mode);
