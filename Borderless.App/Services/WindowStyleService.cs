using System.Runtime.InteropServices;
using Borderless.App.Helpers;
using Borderless.App.Models;
using Borderless.App.Native;

namespace Borderless.App.Services;

public sealed class WindowStyleService
{
    private const int StandardChromeStyle =
        NativeMethods.WsCaption
        | NativeMethods.WsThickFrame
        | NativeMethods.WsMinimizeBox
        | NativeMethods.WsMaximizeBox
        | NativeMethods.WsSysMenu
        | NativeMethods.WsBorder;

    private const int StandardChromeExStyle =
        NativeMethods.WsExDlgModalFrame
        | NativeMethods.WsExClientEdge
        | NativeMethods.WsExStaticEdge
        | NativeMethods.WsExWindowEdge;

    /// <summary>Bits that trigger a later-tick style rewrite.</summary>
    private const int SoftReassertChromeStyle =
        NativeMethods.WsCaption | NativeMethods.WsThickFrame;

    private readonly Dictionary<nint, ChromeBackup> _chromeBackups = new();
    private readonly HashSet<nint> _managedHwnds = [];
    private readonly Dictionary<nint, bool> _topMostState = new();

    public void ApplyVideo(nint hwnd, ProcessRule rule)
    {
        if (!NativeMethods.IsWindow(hwnd))
        {
            return;
        }

        if (rule.IsBorderless)
        {
            ApplyBorderlessChrome(hwnd);
        }
        else if (_managedHwnds.Contains(hwnd))
        {
            RestoreBorderlessChrome(hwnd);
            _managedHwnds.Remove(hwnd);
            _chromeBackups.Remove(hwnd);
        }

        // A minimized window has no size of its own, so it would be moved on every tick.
        if ((rule.IsExpandToScreen || rule.UseCustomDimension) && !NativeMethods.IsIconic(hwnd))
        {
            ApplyBounds(hwnd, rule);
        }

        // After style/bounds so z-order sticks. Only touch z-order when the rule asks for topmost or we set it
        // earlier: sending NOTOPMOST every tick would strip a topmost flag the app set itself.
        if (rule.IsAlwaysOnTop || _topMostState.GetValueOrDefault(hwnd))
        {
            ApplyAlwaysOnTop(hwnd, rule.IsAlwaysOnTop);
        }
    }

    public void ApplyAlwaysOnTop(nint hwnd, bool enabled)
    {
        if (!NativeMethods.IsWindow(hwnd))
        {
            return;
        }

        NativeMethods.SetWindowPos(
            hwnd,
            enabled ? NativeMethods.HwndTopMost : NativeMethods.HwndNoTopMost,
            0,
            0,
            0,
            0,
            NativeMethods.SwpNoMove | NativeMethods.SwpNoSize | NativeMethods.SwpNoActivate);

        _topMostState[hwnd] = enabled;
    }

    public void SyncActiveWindows(HashSet<nint> activeHwnds)
    {
        foreach (var hwnd in CollectTrackedHwnds())
        {
            if (activeHwnds.Contains(hwnd))
            {
                continue;
            }

            Release(hwnd);
        }
    }

    public void Forget(nint hwnd)
    {
        _chromeBackups.Remove(hwnd);
        _managedHwnds.Remove(hwnd);
        _topMostState.Remove(hwnd);
    }

    public void PruneClosed()
    {
        foreach (var hwnd in CollectTrackedHwnds())
        {
            if (!NativeMethods.IsWindow(hwnd))
            {
                Forget(hwnd);
            }
        }
    }

    public static (int Width, int Height) GetPrimaryMonitorSize()
    {
        if (!TryGetMonitorRect(IntPtr.Zero, out var rect, out _))
        {
            return (1920, 1080);
        }

        return (rect.Right - rect.Left, rect.Bottom - rect.Top);
    }

    private void Release(nint hwnd)
    {
        if (NativeMethods.IsWindow(hwnd))
        {
            if (_managedHwnds.Contains(hwnd))
            {
                RestoreBorderlessChrome(hwnd);
            }

            if (_topMostState.TryGetValue(hwnd, out var wasTopMost) && wasTopMost)
            {
                NativeMethods.SetWindowPos(
                    hwnd,
                    NativeMethods.HwndNoTopMost,
                    0,
                    0,
                    0,
                    0,
                    NativeMethods.SwpNoMove | NativeMethods.SwpNoSize | NativeMethods.SwpNoActivate);
            }
        }

        Forget(hwnd);
    }

    private List<nint> CollectTrackedHwnds()
    {
        var set = new HashSet<nint>(_managedHwnds);
        foreach (var hwnd in _chromeBackups.Keys)
        {
            set.Add(hwnd);
        }

        foreach (var hwnd in _topMostState.Keys)
        {
            set.Add(hwnd);
        }

        return set.ToList();
    }

    private void ApplyBorderlessChrome(nint hwnd)
    {
        var currentStyle = ReadStyle(hwnd, NativeMethods.GwlStyle);
        var currentExStyle = ReadStyle(hwnd, NativeMethods.GwlExStyle);
        var isFirstApply = !_managedHwnds.Contains(hwnd);

        if (!_chromeBackups.ContainsKey(hwnd))
        {
            var restoreStyle = (currentStyle | StandardChromeStyle) & ~NativeMethods.WsPopup;
            var restoreExStyle = currentExStyle | NativeMethods.WsExWindowEdge;
            _chromeBackups[hwnd] = new ChromeBackup(restoreStyle, restoreExStyle);
        }

        _managedHwnds.Add(hwnd);

        var needsStrip = isFirstApply
            ? (currentStyle & StandardChromeStyle) != 0 || (currentExStyle & StandardChromeExStyle) != 0
            : (currentStyle & SoftReassertChromeStyle) != 0;

        if (!needsStrip)
        {
            return;
        }

        NativeMethods.SetWindowLongPtr(
            hwnd,
            NativeMethods.GwlStyle,
            new IntPtr(currentStyle & ~StandardChromeStyle));
        NativeMethods.SetWindowLongPtr(
            hwnd,
            NativeMethods.GwlExStyle,
            new IntPtr(currentExStyle & ~StandardChromeExStyle));
        NotifyFrameChanged(hwnd, redraw: isFirstApply);
    }

    private void RestoreBorderlessChrome(nint hwnd)
    {
        if (_chromeBackups.TryGetValue(hwnd, out var backup))
        {
            NativeMethods.SetWindowLongPtr(hwnd, NativeMethods.GwlStyle, new IntPtr(backup.Style));
            NativeMethods.SetWindowLongPtr(hwnd, NativeMethods.GwlExStyle, new IntPtr(backup.ExStyle));
        }
        else
        {
            ForceStandardChrome(hwnd);
        }

        NotifyFrameChanged(hwnd, redraw: true);
    }

    private static void ForceStandardChrome(nint hwnd)
    {
        var style = (ReadStyle(hwnd, NativeMethods.GwlStyle) & ~NativeMethods.WsPopup) | StandardChromeStyle;
        NativeMethods.SetWindowLongPtr(hwnd, NativeMethods.GwlStyle, new IntPtr(style));

        var exStyle = ReadStyle(hwnd, NativeMethods.GwlExStyle) | NativeMethods.WsExWindowEdge;
        NativeMethods.SetWindowLongPtr(hwnd, NativeMethods.GwlExStyle, new IntPtr(exStyle));
    }

    private static void NotifyFrameChanged(nint hwnd, bool redraw)
    {
        NativeMethods.SetWindowPos(
            hwnd,
            IntPtr.Zero,
            0,
            0,
            0,
            0,
            NativeMethods.SwpNoMove
            | NativeMethods.SwpNoSize
            | NativeMethods.SwpNoZOrder
            | NativeMethods.SwpFrameChanged
            | NativeMethods.SwpNoActivate);

        if (!redraw)
        {
            return;
        }

        NativeMethods.RedrawWindow(
            hwnd,
            IntPtr.Zero,
            IntPtr.Zero,
            NativeMethods.RdwFrame
            | NativeMethods.RdwInvalidate
            | NativeMethods.RdwAllChildren
            | NativeMethods.RdwUpdateNow);
    }

    private static void ApplyBounds(nint hwnd, ProcessRule rule)
    {
        var chosen = string.IsNullOrEmpty(rule.MonitorId) ? null : Monitors.Find(Monitors.List(), rule.MonitorId);
        if (chosen is null && rule.UseCustomDimension && !string.IsNullOrEmpty(rule.MonitorId))
        {
            // X and Y count from a monitor that is not connected.
            return;
        }

        if (!TryGetMonitorRect(hwnd, out var monitor, out var workArea))
        {
            return;
        }

        if (chosen is not null)
        {
            (monitor, workArea) = (chosen.Bounds, chosen.WorkArea);
        }

        var target = TargetRect(rule, monitor, fromMonitor: chosen is not null);
        var (targetX, targetY) = (target.Left, target.Top);
        var (targetWidth, targetHeight) = (target.Right - target.Left, target.Bottom - target.Top);

        if (rule.IsBorderless)
        {
            if (NativeWindowGeometry.TryGetClientScreenRect(hwnd, out var client)
                && client.Left == targetX
                && client.Top == targetY
                && client.Right - client.Left == targetWidth
                && client.Bottom - client.Top == targetHeight)
            {
                return;
            }

            NativeMethods.SetWindowPos(
                hwnd,
                IntPtr.Zero,
                targetX,
                targetY,
                targetWidth,
                targetHeight,
                NativeMethods.SwpNoZOrder | NativeMethods.SwpNoActivate | NativeMethods.SwpFrameChanged);
            return;
        }

        var clientRect = new NativeMethods.Rect
        {
            Left = targetX,
            Top = targetY,
            Right = targetX + targetWidth,
            Bottom = targetY + targetHeight
        };

        var style = ReadStyle(hwnd, NativeMethods.GwlStyle);
        var exStyle = ReadStyle(hwnd, NativeMethods.GwlExStyle);
        if (!rule.UseCustomDimension && NativeMethods.GetWindowRect(hwnd, out var outer))
        {
            // Max size with a frame: the title bar has to stay on screen, so fill the area above the taskbar.
            var visible = NativeMethods.DwmGetWindowAttribute(hwnd, NativeMethods.DwmwaExtendedFrameBounds, out var frame, Marshal.SizeOf<NativeMethods.Rect>()) == 0
                ? frame
                : outer;
            clientRect = FramedRect(workArea, outer, visible);
        }
        else if (!NativeMethods.AdjustWindowRectEx(ref clientRect, style, false, exStyle))
        {
            NativeMethods.SetWindowPos(
                hwnd,
                IntPtr.Zero,
                targetX,
                targetY,
                targetWidth,
                targetHeight,
                NativeMethods.SwpNoZOrder | NativeMethods.SwpNoActivate | NativeMethods.SwpFrameChanged);
            return;
        }

        // Already in place: a frame-changing SetWindowPos every tick makes some games hitch.
        if (NativeMethods.GetWindowRect(hwnd, out var current)
            && current.Left == clientRect.Left
            && current.Top == clientRect.Top
            && current.Right == clientRect.Right
            && current.Bottom == clientRect.Bottom)
        {
            return;
        }

        NativeMethods.SetWindowPos(
            hwnd,
            IntPtr.Zero,
            clientRect.Left,
            clientRect.Top,
            clientRect.Right - clientRect.Left,
            clientRect.Bottom - clientRect.Top,
            NativeMethods.SwpNoZOrder | NativeMethods.SwpNoActivate | NativeMethods.SwpFrameChanged);
    }

    /// <summary>The area a rule wants; custom X and Y count from the monitor's corner only when the rule chose a monitor.</summary>
    internal static NativeMethods.Rect TargetRect(ProcessRule rule, NativeMethods.Rect monitor, bool fromMonitor)
    {
        if (!rule.UseCustomDimension)
        {
            return monitor;
        }

        var x = rule.CustomX + (fromMonitor ? monitor.Left : 0);
        var y = rule.CustomY + (fromMonitor ? monitor.Top : 0);
        return new NativeMethods.Rect
        {
            Left = x,
            Top = y,
            Right = x + (rule.CustomWidth > 0 ? rule.CustomWidth : monitor.Right - monitor.Left),
            Bottom = y + (rule.CustomHeight > 0 ? rule.CustomHeight : monitor.Bottom - monitor.Top)
        };
    }

    /// <summary>Window rectangle whose visible frame fills the work area; Windows adds invisible resize borders outside it.</summary>
    internal static NativeMethods.Rect FramedRect(NativeMethods.Rect workArea, NativeMethods.Rect outer, NativeMethods.Rect visible) => new()
    {
        Left = workArea.Left - (visible.Left - outer.Left),
        Top = workArea.Top - (visible.Top - outer.Top),
        Right = workArea.Right + (outer.Right - visible.Right),
        Bottom = workArea.Bottom + (outer.Bottom - visible.Bottom)
    };

    private static bool TryGetMonitorRect(nint hwnd, out NativeMethods.Rect monitorRect, out NativeMethods.Rect workArea)
    {
        var monitor = hwnd == IntPtr.Zero
            ? NativeMethods.MonitorFromPoint(new NativeMethods.Point { X = 0, Y = 0 }, NativeMethods.MonitorDefaultToNearest)
            : NativeMethods.MonitorFromWindow(hwnd, NativeMethods.MonitorDefaultToNearest);

        var info = new NativeMethods.MonitorInfoEx
        {
            Size = System.Runtime.InteropServices.Marshal.SizeOf<NativeMethods.MonitorInfoEx>()
        };

        if (!NativeMethods.GetMonitorInfo(monitor, ref info))
        {
            monitorRect = workArea = default;
            return false;
        }

        monitorRect = info.Monitor;
        workArea = info.Work;
        return true;
    }

    private static int ReadStyle(nint hwnd, int index) =>
        unchecked((int)NativeMethods.GetWindowLongPtr(hwnd, index).ToInt64());

    private readonly record struct ChromeBackup(int Style, int ExStyle);
}
