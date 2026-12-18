using Borderless.App.Helpers;
using Borderless.App.Models;
using Borderless.App.Native;

namespace Borderless.App.Services;

/// <summary>Cursor clip, hide, and menu removal for matched windows.</summary>
public sealed class InputCaptureService : IDisposable
{
    private readonly Dictionary<nint, nint> _menuBackups = new();
    private readonly HashSet<nint> _menusRemoved = [];
    private nint _clipHwnd;
    private bool _cursorHidden;
    private bool _disposed;

    // Standard system cursor ids (OCR_*): arrow, I-beam, wait, cross, up, the four sizers, size-all, no, hand, app-starting, help.
    private static readonly uint[] SystemCursorIds =
        [32512, 32513, 32514, 32515, 32516, 32642, 32643, 32644, 32645, 32646, 32648, 32649, 32650, 32651];

    public InputCaptureService()
    {
        // A crash or kill while hidden leaves blank system cursors behind; reload the user's scheme on start.
        RestoreSystemCursors();
    }

    public void Apply(nint hwnd, ProcessRule rule, bool isForeground)
    {
        if (_disposed || !NativeMethods.IsWindow(hwnd))
        {
            return;
        }

        ApplyMenu(hwnd, rule.RemoveGameMenus);

        if (!isForeground)
        {
            return;
        }

        if (rule.LockCursor)
        {
            ClipToWindow(hwnd);
        }
        else if (_clipHwnd == hwnd)
        {
            ClearClip();
        }

        if (rule.HideCursor)
        {
            EnsureCursorHidden();
        }
        else
        {
            EnsureCursorVisible();
        }
    }

    /// <summary>Drop capture for dead matches; clear clip/hide if foreground is not a target.</summary>
    public void SyncActiveWindows(HashSet<nint> activeHwnds, nint foregroundHwnd, bool foregroundWantsClip, bool foregroundWantsHide)
    {
        foreach (var hwnd in _menusRemoved.ToList())
        {
            if (!activeHwnds.Contains(hwnd) || !NativeMethods.IsWindow(hwnd))
            {
                RestoreMenu(hwnd);
            }
        }

        if (!foregroundWantsClip || foregroundHwnd == 0 || !activeHwnds.Contains(foregroundHwnd))
        {
            ClearClip();
        }

        if (!foregroundWantsHide || foregroundHwnd == 0 || !activeHwnds.Contains(foregroundHwnd))
        {
            EnsureCursorVisible();
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        ClearClip();
        EnsureCursorVisible();

        foreach (var hwnd in _menusRemoved.ToList())
        {
            RestoreMenu(hwnd);
        }

        _menuBackups.Clear();
        _menusRemoved.Clear();
    }

    private void ApplyMenu(nint hwnd, bool remove)
    {
        if (remove)
        {
            if (_menusRemoved.Contains(hwnd))
            {
                return;
            }

            var menu = NativeMethods.GetMenu(hwnd);
            if (menu != IntPtr.Zero)
            {
                _menuBackups[hwnd] = menu;
                _ = NativeMethods.SetMenu(hwnd, IntPtr.Zero);
                _ = NativeMethods.DrawMenuBar(hwnd);
            }

            _menusRemoved.Add(hwnd);
            return;
        }

        if (_menusRemoved.Contains(hwnd))
        {
            RestoreMenu(hwnd);
        }
    }

    private void RestoreMenu(nint hwnd)
    {
        if (_menuBackups.TryGetValue(hwnd, out var menu) && NativeMethods.IsWindow(hwnd))
        {
            _ = NativeMethods.SetMenu(hwnd, menu);
            _ = NativeMethods.DrawMenuBar(hwnd);
        }

        _menuBackups.Remove(hwnd);
        _menusRemoved.Remove(hwnd);
    }

    private void ClipToWindow(nint hwnd)
    {
        if (!NativeWindowGeometry.TryGetClientScreenRect(hwnd, out var clip)
            || clip.Right <= clip.Left
            || clip.Bottom <= clip.Top)
        {
            return;
        }

        // Compare with the live clip, not a remembered one: Windows (Win+L, UAC, Ctrl+Alt+Del) and games
        // release or change it on their own while the same window stays focused.
        if (NativeMethods.GetClipCursor(out var current) && RectEquals(current, clip))
        {
            _clipHwnd = hwnd;
            return;
        }

        _ = NativeMethods.ClipCursor(ref clip);
        _clipHwnd = hwnd;
    }

    private void ClearClip()
    {
        if (_clipHwnd == 0)
        {
            return;
        }

        _ = NativeMethods.ClipCursor(IntPtr.Zero);
        _clipHwnd = 0;
    }

    private static IntPtr CreateBlankCursor()
    {
        // 32x32 monochrome: AND mask all 1s + XOR mask all 0s = fully transparent.
        var and = new byte[32 * 32 / 8];
        Array.Fill(and, (byte)0xFF);
        return NativeMethods.CreateCursor(IntPtr.Zero, 0, 0, 32, 32, and, new byte[and.Length]);
    }

    private static void RestoreSystemCursors() =>
        _ = NativeMethods.SystemParametersInfo(NativeMethods.SpiSetCursors, 0, IntPtr.Zero, 0);

    private static bool RectEquals(NativeMethods.Rect a, NativeMethods.Rect b) =>
        a.Left == b.Left && a.Top == b.Top && a.Right == b.Right && a.Bottom == b.Bottom;

    private void EnsureCursorHidden()
    {
        if (_cursorHidden)
        {
            return;
        }

        // ShowCursor only affects this app's own thread, so swap every system cursor for a blank one instead.
        foreach (var id in SystemCursorIds)
        {
            var blank = CreateBlankCursor();
            if (blank != IntPtr.Zero)
            {
                _ = NativeMethods.SetSystemCursor(blank, id); // takes ownership of the handle
            }
        }

        _cursorHidden = true;
    }

    private void EnsureCursorVisible()
    {
        if (!_cursorHidden)
        {
            return;
        }

        RestoreSystemCursors();
        _cursorHidden = false;
    }
}
