using System.Runtime.InteropServices;

namespace Borderless.App.Native;

/// <summary>A connected monitor. <paramref name="Id"/> is its device interface path, which stays the same when Windows renumbers displays; <paramref name="Device"/> (\\.\DISPLAY1) does not.</summary>
internal sealed record MonitorEntry(string Id, int Number, bool IsMain, NativeMethods.Rect Bounds, NativeMethods.Rect WorkArea, string Device = "")
{
    public int Width => Bounds.Right - Bounds.Left;

    public int Height => Bounds.Bottom - Bounds.Top;
}

internal static class Monitors
{
    public static List<MonitorEntry> List()
    {
        var found = new List<(int Display, MonitorEntry Monitor)>();
        NativeMethods.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (handle, _, _, _) =>
        {
            var info = new NativeMethods.MonitorInfoEx { Size = Marshal.SizeOf<NativeMethods.MonitorInfoEx>() };
            var device = new NativeMethods.DisplayDevice { Size = Marshal.SizeOf<NativeMethods.DisplayDevice>() };
            if (NativeMethods.GetMonitorInfo(handle, ref info)
                && NativeMethods.EnumDisplayDevices(info.DeviceName, 0, ref device, NativeMethods.EddGetDeviceInterfaceName))
            {
                _ = int.TryParse(info.DeviceName.AsSpan(info.DeviceName.LastIndexOf('Y') + 1), out var display);
                found.Add((display, new MonitorEntry(device.DeviceId, 0, (info.Flags & NativeMethods.MonitorInfoPrimary) != 0, info.Monitor, info.Work, info.DeviceName)));
            }

            return true;
        }, IntPtr.Zero);

        // DISPLAY numbers can have gaps (DISPLAY5, DISPLAY6) after driver updates: count from 1 in their order.
        return found.OrderBy(m => m.Display).Select((m, i) => m.Monitor with { Number = i + 1 }).ToList();
    }

    public static MonitorEntry? Find(IEnumerable<MonitorEntry> monitors, string? id) =>
        string.IsNullOrEmpty(id) ? null : monitors.FirstOrDefault(m => string.Equals(m.Id, id, StringComparison.OrdinalIgnoreCase));
}
