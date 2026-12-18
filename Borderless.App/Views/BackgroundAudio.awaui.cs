using AwAUI.Platform;
using AwAUI.UI;

namespace Borderless.App.Views;

public enum AudioMode
{
    Off,
    Mute,
    Custom,
}

/// <summary>Background audio for a rule: Off / Mute / Custom level. Stored as a switch plus a level (0 = mute).</summary>
public partial class BackgroundAudio
{
    private const int FirstCustomLevel = 30;

    private bool _dragging;

    public bool IsOn { get; set; }

    public int Volume { get; set; }

    public Action<bool, int>? Changed { get; set; }

    private AudioMode Mode => !IsOn ? AudioMode.Off : Volume <= 0 ? AudioMode.Mute : AudioMode.Custom;

    private string SegClass(AudioMode mode) => mode == Mode ? "bga-btn bga-on" : "bga-btn";

    // Custom never stores 0: that would read back as Mute.
    private static int CustomLevel(int percent) => Math.Clamp(percent, 5, 100);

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

    // The value bubble shows while the slider is held; the release can land anywhere in the window.
    private void StartDrag(PointerEvent e)
    {
        if (e.Button != PointerButtons.Left || Root?.Input is not { } input)
        {
            return;
        }

        _dragging = true;
        input.PreviewPointerUp += EndDrag;
        Invalidate();
    }

    private void EndDrag(PointerEvent e)
    {
        if (Root?.Input is { } input)
        {
            input.PreviewPointerUp -= EndDrag;
        }

        _dragging = false;
        Invalidate();
    }

    protected override void OnUnmount()
    {
        if (Root?.Input is { } input)
        {
            input.PreviewPointerUp -= EndDrag;
        }
    }
}
