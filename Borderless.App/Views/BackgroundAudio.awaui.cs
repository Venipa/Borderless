namespace Borderless.App.Views;

public enum AudioMode
{
    Off,
    Mute,
    Custom,
}

/// <summary>Game volume for a rule: Off / Mute / Custom (level in front + level in background). Stored as a switch plus a level (0 = mute).</summary>
public partial class BackgroundAudio
{
    private const int FirstCustomLevel = 30;

    public bool IsOn { get; set; }

    public int Volume { get; set; }

    public Action<bool, int>? Changed { get; set; }

    /// <summary>Stored in-front level; null = put back the level the game had before it was lowered.</summary>
    public int? FrontVolume { get; set; }

    /// <summary>The running game's level, shown with a live dot while <see cref="FrontVolume"/> is null.</summary>
    public int? FrontLive { get; set; }

    public string? FrontLiveTip { get; set; }

    public Action<int>? FrontChanged { get; set; }

    private int ShownFront => FrontVolume ?? FrontLive ?? 100;

    private AudioMode Mode => !IsOn ? AudioMode.Off : Volume <= 0 ? AudioMode.Mute : AudioMode.Custom;

    private string SegClass(AudioMode mode) => mode == Mode ? "bga-btn bga-on" : "bga-btn";

    private void Pick(AudioMode mode)
    {
        switch (mode)
        {
            case AudioMode.Off:
                Set(false, Volume);
                break;
            case AudioMode.Mute:
                Set(true, 0);
                break;
            default:
                Set(true, Volume > 0 ? Volume : FirstCustomLevel);
                break;
        }
    }

    private void Set(bool on, int volume)
    {
        if (on != IsOn || volume != Volume)
        {
            Changed?.Invoke(on, volume);
        }
    }
}
