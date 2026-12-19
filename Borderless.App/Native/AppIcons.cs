using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using AwAUI;
using AwAUI.Graphics;
using AwAUI.Imaging;
using AwAUI.UI;
using Borderless.App.Helpers;

namespace Borderless.App.Native;

/// <summary>Program icons by path. Read once on a background thread and kept until the app exits.</summary>
internal static class AppIcons
{
    // Shown at 16 px, so this stays sharp up to 200 % scaling.
    private const int Size = 32;

    private static readonly ConcurrentDictionary<string, ImageSource?> Cache = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The icon if it was already read, else null.</summary>
    public static ImageSource? Get(string? path) => path is not null && Cache.TryGetValue(path, out var icon) ? icon : null;

    /// <summary>Reads the icons that are still missing, then refreshes the UI once.</summary>
    public static void Load(IEnumerable<string?> paths)
    {
        var missing = paths.OfType<string>().Where(p => !Cache.ContainsKey(p)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (missing.Count == 0)
        {
            return;
        }

        _ = Task.Run(() =>
        {
            foreach (var path in missing)
            {
                Cache[path] = Read(path) is { } bitmap ? ImageSource.FromBitmap(bitmap) : null;
            }

            UiRefresh.Request();
        });
    }

    /// <summary>Null when the file has no icon or cannot be read.</summary>
    internal static Bitmap? Read(string path)
    {
        if (PrivateExtractIcons(path, 0, Size, Size, out var icon, out _, 1, 0) is 0 or uint.MaxValue || icon == IntPtr.Zero)
        {
            return null;
        }

        try
        {
            if (!GetIconInfo(icon, out var info))
            {
                return null;
            }

            try
            {
                // No colour bitmap: a black and white icon.
                return info.Color == IntPtr.Zero || Pixels(info.Color) is not { } color || Pixels(info.Mask) is not { } mask
                    ? null
                    : Bitmap.FromRgbaUnpremultiplied(ToRgba(color, mask), new PixelSize(Size, Size));
            }
            finally
            {
                DeleteObject(info.Color);
                DeleteObject(info.Mask);
            }
        }
        finally
        {
            DestroyIcon(icon);
        }
    }

    /// <summary>BGRA to RGBA. Icons without an alpha channel take their shape from the mask (white = see-through).</summary>
    internal static byte[] ToRgba(byte[] color, byte[] mask)
    {
        var hasAlpha = false;
        for (var i = 3; i < color.Length && !hasAlpha; i += 4)
        {
            hasAlpha = color[i] != 0;
        }

        var rgba = new byte[color.Length];
        for (var i = 0; i < color.Length; i += 4)
        {
            rgba[i] = color[i + 2];
            rgba[i + 1] = color[i + 1];
            rgba[i + 2] = color[i];
            rgba[i + 3] = hasAlpha ? color[i + 3] : mask[i] == 0 ? (byte)255 : (byte)0;
        }

        return rgba;
    }

    private static byte[]? Pixels(IntPtr bitmap)
    {
        // Negative height: top row first.
        var header = new BitmapHeader { Size = 40, Width = Size, Height = -Size, Planes = 1, BitCount = 32 };
        var pixels = new byte[Size * Size * 4];
        var dc = GetDC(IntPtr.Zero);
        try
        {
            return GetDIBits(dc, bitmap, 0, Size, pixels, ref header, 0) == Size ? pixels : null;
        }
        finally
        {
            _ = ReleaseDC(IntPtr.Zero, dc);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct IconInfo
    {
        public int IsIcon;
        public int HotspotX;
        public int HotspotY;
        public IntPtr Mask;
        public IntPtr Color;
    }

    // BITMAPINFO with room for the colour table GetDIBits may write.
    [StructLayout(LayoutKind.Sequential, Size = 40 + 256 * 4)]
    private struct BitmapHeader
    {
        public int Size;
        public int Width;
        public int Height;
        public short Planes;
        public short BitCount;
    }

    [DllImport("user32.dll", EntryPoint = "PrivateExtractIconsW", CharSet = CharSet.Unicode)]
    private static extern uint PrivateExtractIcons(string file, int index, int width, int height, out IntPtr icon, out uint id, uint count, uint flags);

    [DllImport("user32.dll")]
    private static extern bool GetIconInfo(IntPtr icon, out IconInfo info);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr icon);

    [DllImport("user32.dll")]
    private static extern IntPtr GetDC(IntPtr window);

    [DllImport("user32.dll")]
    private static extern int ReleaseDC(IntPtr window, IntPtr dc);

    [DllImport("gdi32.dll")]
    private static extern int GetDIBits(IntPtr dc, IntPtr bitmap, uint start, uint lines, byte[] bits, ref BitmapHeader info, uint usage);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr handle);
}
