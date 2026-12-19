using Borderless.App.Native;
using Borderless.App.Services;

namespace Borderless.Tests;

public class WindowBoundsTests
{
    [Fact]
    public void FramedRect_puts_the_visible_frame_on_the_work_area()
    {
        // Left monitor, Windows 11 frame: 7 px invisible borders left, right and bottom, none on top.
        var rect = WindowStyleService.FramedRect(
            workArea: Rect(-2560, -2, 0, 1396),
            outer: Rect(100, 100, 914, 707),
            visible: Rect(107, 100, 907, 700));

        Assert.Equal((-2567, -2, 7, 1403), (rect.Left, rect.Top, rect.Right, rect.Bottom));
    }

    private static NativeMethods.Rect Rect(int left, int top, int right, int bottom) =>
        new() { Left = left, Top = top, Right = right, Bottom = bottom };
}
