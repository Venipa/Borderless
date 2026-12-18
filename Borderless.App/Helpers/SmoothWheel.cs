using AwAUI.Platform;
using AwAUI.UI;

namespace Borderless.App.Helpers;

/// <summary>
/// Smooth mouse-wheel scrolling for one ScrollViewer: AwAUI animates a notch in a fixed 140ms, which reads as
/// blocky. This takes over plain (non-precise) wheel notches and glides 260ms ease-out; quick notches
/// add up to one longer glide. Touchpads and Shift+wheel stay with AwAUI.
/// </summary>
public sealed class SmoothWheel
{
    private static readonly ScrollAnimation Glide = new()
    {
        Duration = TimeSpan.FromMilliseconds(260),
        Easing = ScrollEasing.EaseOut,
    };

    private double _target = double.NaN;

    public ScrollController Controller { get; } = new();

    public void OnWheel(WheelEvent e)
    {
        var c = Controller;
        if (e.IsPrecise || e.DeltaY == 0 || (e.Modifiers & KeyModifiers.Shift) != 0 || c.MaxOffset.Y <= 0)
        {
            return;
        }

        var from = c.IsScrolling && !double.IsNaN(_target) ? _target : c.OffsetY;
        var target = Math.Clamp(from + e.DeltaY, 0, c.MaxOffset.Y);
        if (target == from)
        {
            return; // at the edge: let the wheel chain to an outer scroller
        }

        e.PreventDefault();
        e.StopPropagation();
        _target = target;
        _ = c.ScrollTo(c.OffsetX, target, Glide);
        Native.FramePacing.PumpFor(BorderlessApp.MainWindowHandle, Glide.Duration + TimeSpan.FromMilliseconds(40));
    }
}
