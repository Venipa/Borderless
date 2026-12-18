using System.Runtime.InteropServices;

namespace Borderless.App.Native;

/// <summary>
/// AwAUI paces animation frames with a 12ms WM_TIMER. At Windows' default 15.6ms timer tick that lands at ~64 fps,
/// which feels laggy on high-refresh monitors. This raises timer resolution while the window is visible (~83 fps,
/// AwAUI's intended cap) and, during wheel glides, repaints once per DWM vsync so a 144 Hz screen gets every frame.
/// </summary>
internal static class FramePacing
{
    private static readonly object Gate = new();
    private static bool _active;
    private static long _pumpUntil;
    private static Thread? _pump;

    /// <summary>True while the main window is shown; false when it is hidden to the tray.</summary>
    public static bool Active
    {
        set
        {
            lock (Gate)
            {
                if (value == _active)
                {
                    return;
                }

                _active = value;
                _ = value ? TimeBeginPeriod(1) : TimeEndPeriod(1);
            }
        }
    }

    /// <summary>Repaint <paramref name="hwnd"/> on every vsync for the next <paramref name="duration"/>.</summary>
    public static void PumpFor(IntPtr hwnd, TimeSpan duration)
    {
        if (hwnd == IntPtr.Zero)
        {
            return;
        }

        lock (Gate)
        {
            Interlocked.Exchange(ref _pumpUntil, Environment.TickCount64 + (long)duration.TotalMilliseconds);
            if (_pump is { IsAlive: true })
            {
                return;
            }

            _pump = new Thread(() =>
            {
                while (Environment.TickCount64 < Interlocked.Read(ref _pumpUntil))
                {
                    if (DwmFlush() < 0)
                    {
                        Thread.Sleep(7); // composition off: fall back to a ~144 Hz sleep
                    }

                    InvalidateRect(hwnd, IntPtr.Zero, false);
                }
            })
            { IsBackground = true, Name = "Borderless frame pump" };
            _pump.Start();
        }
    }

    [DllImport("winmm.dll", EntryPoint = "timeBeginPeriod")]
    private static extern uint TimeBeginPeriod(uint period);

    [DllImport("winmm.dll", EntryPoint = "timeEndPeriod")]
    private static extern uint TimeEndPeriod(uint period);

    [DllImport("dwmapi.dll")]
    private static extern int DwmFlush();

    [DllImport("user32.dll")]
    private static extern bool InvalidateRect(IntPtr hwnd, IntPtr rect, bool erase);
}
