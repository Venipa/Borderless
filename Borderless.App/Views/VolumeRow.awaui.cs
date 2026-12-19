using AwAUI.Platform;
using AwAUI.UI;

namespace Borderless.App.Views;

/// <summary>One labelled level row: slider with ticks and a drag bubble, number box, %. Levels are 5-100.</summary>
public partial class VolumeRow
{
    private bool _dragging;

    public string Label { get; set; } = "";

    public int Value { get; set; }

    public bool IsEnabled { get; set; } = true;

    /// <summary>When set, a dot after the label marks the value as read live from the game; this is its tooltip.</summary>
    public string? LiveTip { get; set; }

    public Action<int>? ValueChanged { get; set; }

    // Never 5% below: 0 would read back as Mute.
    private void Set(int percent)
    {
        percent = Math.Clamp(percent, 5, 100);
        if (percent != Value)
        {
            ValueChanged?.Invoke(percent);
        }
    }

    // The value bubble shows while the slider is held; the release can land anywhere in the window.
    private void StartDrag(PointerEvent e)
    {
        if (!IsEnabled || e.Button != PointerButtons.Left || Root?.Input is not { } input)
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
