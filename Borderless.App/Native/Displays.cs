using System.Runtime.InteropServices;
using Borderless.App.Models;

namespace Borderless.App.Native;

internal interface IDisplays
{
    List<MonitorEntry> Monitors();

    /// <summary>What Windows lists for this monitor, largest size and highest rate first.</summary>
    List<DisplayMode> Modes(MonitorEntry monitor);

    DisplayMode? Current(MonitorEntry monitor);

    /// <summary>The mode saved in the Windows display settings.</summary>
    DisplayMode? Saved(MonitorEntry monitor);

    /// <summary>Switches until the next restart at most; null goes back to the saved mode.</summary>
    bool Set(MonitorEntry monitor, DisplayMode? mode);
}

internal sealed class Displays : IDisplays
{
    private const int CurrentSettings = -1;
    private const int RegistrySettings = -2;
    private const uint Interlaced = 2;
    private const uint SizeAndRateFields = 0x80000 | 0x100000 | 0x400000;
    private const uint CdsTest = 2;
    private const uint CdsFullscreen = 4;

    public List<MonitorEntry> Monitors() => Native.Monitors.List();

    public List<DisplayMode> Modes(MonitorEntry monitor)
    {
        var modes = new List<DisplayMode>();
        if (Read(monitor, CurrentSettings) is not { } current)
        {
            return modes;
        }

        for (var i = 0; Read(monitor, i) is { } mode; i++)
        {
            // 0 and 1 stand for the default rate of the hardware.
            if (mode.BitsPerPixel == current.BitsPerPixel && (mode.Flags & Interlaced) == 0 && mode.Rate > 1)
            {
                modes.Add(ToMode(mode));
            }
        }

        return modes.Distinct().OrderByDescending(m => m.Width).ThenByDescending(m => m.Height).ThenByDescending(m => m.Rate).ToList();
    }

    public DisplayMode? Current(MonitorEntry monitor) => Read(monitor, CurrentSettings) is { } mode ? ToMode(mode) : null;

    public DisplayMode? Saved(MonitorEntry monitor) => Read(monitor, RegistrySettings) is { } mode ? ToMode(mode) : null;

    public bool Set(MonitorEntry monitor, DisplayMode? mode)
    {
        if (mode is null)
        {
            return ChangeDisplaySettingsEx(monitor.Device, IntPtr.Zero, IntPtr.Zero, 0, IntPtr.Zero) == 0;
        }

        var settings = new DevMode
        {
            Size = (ushort)Marshal.SizeOf<DevMode>(),
            Fields = SizeAndRateFields,
            Width = (uint)mode.Width,
            Height = (uint)mode.Height,
            Rate = (uint)mode.Rate
        };
        return ChangeDisplaySettingsEx(monitor.Device, ref settings, IntPtr.Zero, CdsTest, IntPtr.Zero) == 0
            && ChangeDisplaySettingsEx(monitor.Device, ref settings, IntPtr.Zero, CdsFullscreen, IntPtr.Zero) == 0;
    }

    private static DevMode? Read(MonitorEntry monitor, int index)
    {
        var mode = new DevMode { Size = (ushort)Marshal.SizeOf<DevMode>() };
        return EnumDisplaySettingsEx(monitor.Device, index, ref mode, 0) ? mode : null;
    }

    private static DisplayMode ToMode(DevMode mode) => new((int)mode.Width, (int)mode.Height, (int)mode.Rate);

    [DllImport("user32.dll", EntryPoint = "EnumDisplaySettingsExW", CharSet = CharSet.Unicode)]
    private static extern bool EnumDisplaySettingsEx(string device, int index, ref DevMode mode, uint flags);

    [DllImport("user32.dll", EntryPoint = "ChangeDisplaySettingsExW", CharSet = CharSet.Unicode)]
    private static extern int ChangeDisplaySettingsEx(string device, ref DevMode mode, IntPtr hwnd, uint flags, IntPtr param);

    [DllImport("user32.dll", EntryPoint = "ChangeDisplaySettingsExW", CharSet = CharSet.Unicode)]
    private static extern int ChangeDisplaySettingsEx(string device, IntPtr mode, IntPtr hwnd, uint flags, IntPtr param);

    /// <summary>DEVMODEW, only the fields used here.</summary>
    [StructLayout(LayoutKind.Explicit, Size = 220)]
    private struct DevMode
    {
        [FieldOffset(68)] public ushort Size;
        [FieldOffset(72)] public uint Fields;
        [FieldOffset(168)] public uint BitsPerPixel;
        [FieldOffset(172)] public uint Width;
        [FieldOffset(176)] public uint Height;
        [FieldOffset(180)] public uint Flags;
        [FieldOffset(184)] public uint Rate;
    }
}
