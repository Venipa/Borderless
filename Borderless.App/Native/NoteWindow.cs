using System.Runtime.InteropServices;

namespace Borderless.App.Native;

/// <summary>
/// Short note at the top centre of a window's monitor. A plain layered Win32 window, because it must never activate,
/// must let clicks through, and is gone completely once it closes. UI thread only.
/// </summary>
internal static class NoteWindow
{
    private const int DurationMs = 1500;
    private const int Background = 0x202020;
    private const int Edge = 0x454545;

    // The app's font; GDI has no fallback list, and Windows 10 lacks the variable one.
    private static readonly string FontFace = OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000) ? "Segoe UI Variable Text" : "Segoe UI";

    private static IntPtr _hwnd;
    private static int _version;

    public static void Show(IntPtr target, string title, string? sub)
    {
        Close();
        var monitor = NativeMethods.MonitorFromWindow(target, NativeMethods.MonitorDefaultToNearest);
        var info = new NativeMethods.MonitorInfoEx { Size = Marshal.SizeOf<NativeMethods.MonitorInfoEx>() };
        if (!NativeMethods.GetMonitorInfo(monitor, ref info))
        {
            return;
        }

        var scale = GetDpiForMonitor(monitor, 0, out var dpi, out _) == 0 ? dpi / 96.0 : 1;
        int Px(double value) => (int)Math.Round(value * scale);

        var dc = CreateCompatibleDC(IntPtr.Zero);
        var titleFont = CreateFont(-Px(13), 0, 0, 0, 600, 0, 0, 0, 1, 0, 0, AntialiasedQuality, 0, FontFace);
        var subFont = CreateFont(-Px(11), 0, 0, 0, 400, 0, 0, 0, 1, 0, 0, AntialiasedQuality, 0, FontFace);
        var oldFont = SelectObject(dc, titleFont);
        var titleSize = Measure(dc, title);
        _ = SelectObject(dc, subFont);
        var subSize = string.IsNullOrEmpty(sub) ? default : Measure(dc, sub);

        var width = Math.Min(Math.Max(titleSize.X, subSize.X), Px(420)) + (2 * Px(14));
        var height = titleSize.Y + subSize.Y + (2 * Px(8));
        var header = new BitmapInfo { Size = 40, Width = width, Height = -height, Planes = 1, BitCount = 32 };
        var bitmap = CreateDIBSection(dc, ref header, 0, out var bits, IntPtr.Zero, 0);
        if (bitmap != IntPtr.Zero)
        {
            var oldBitmap = SelectObject(dc, bitmap);
            Span<int> pixels;
            unsafe
            {
                pixels = new Span<int>((void*)bits, width * height);
            }

            pixels.Fill(Background);
            _ = SetBkMode(dc, 1);
            DrawLine(dc, titleFont, title, 0xF5F5F5, Px(8), titleSize.Y);
            DrawLine(dc, subFont, sub, 0xB8B8B8, Px(8) + titleSize.Y, subSize.Y);
            _ = GdiFlush();
            RoundCorners(pixels, width, height, Px(8), Math.Max(1, Px(1)));

            // "Static" needs no window procedure of our own; no title, so it can never match a rule.
            _hwnd = CreateWindowEx(
                WsExTopMost | WsExTransparent | WsExLayered | NativeMethods.WsExToolWindow | WsExNoActivate,
                "Static", null, NativeMethods.WsPopup, 0, 0, 0, 0, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
            var at = new NativeMethods.Point { X = (info.Monitor.Left + info.Monitor.Right - width) / 2, Y = info.Monitor.Top + Px(24) };
            var size = new NativeMethods.Point { X = width, Y = height };
            var from = default(NativeMethods.Point);
            var blend = new BlendFunction { SourceConstantAlpha = 240, AlphaFormat = 1 };
            _ = UpdateLayeredWindow(_hwnd, IntPtr.Zero, ref at, ref size, dc, ref from, 0, ref blend, 2);
            _ = NativeMethods.SetWindowPos(_hwnd, NativeMethods.HwndTopMost, 0, 0, 0, 0,
                NativeMethods.SwpNoMove | NativeMethods.SwpNoSize | NativeMethods.SwpNoActivate | NativeMethods.SwpShowWindow);

            _ = SelectObject(dc, oldBitmap);
            _ = DeleteObject(bitmap);
        }

        _ = SelectObject(dc, oldFont);
        _ = DeleteObject(titleFont);
        _ = DeleteObject(subFont);
        _ = DeleteDC(dc);
        _ = CloseLaterAsync(_version);

        void DrawLine(IntPtr target, IntPtr font, string? text, int color, int top, int lineHeight)
        {
            if (!string.IsNullOrEmpty(text))
            {
                _ = SelectObject(target, font);
                _ = SetTextColor(target, color);
                var line = new NativeMethods.Rect { Left = Px(14), Top = top, Right = width - Px(14), Bottom = top + lineHeight };
                _ = DrawText(target, text, text.Length, ref line, DtCenter | DtSingleLine | DtNoPrefix | DtEndEllipsis);
            }
        }
    }

    private static async Task CloseLaterAsync(int version)
    {
        await Task.Delay(DurationMs).ConfigureAwait(false);
        UiDispatch.Post(() =>
        {
            if (version == _version)
            {
                Close();
            }
        });
    }

    private static void Close()
    {
        _version++;
        if (_hwnd != IntPtr.Zero)
        {
            _ = DestroyWindow(_hwnd);
            _hwnd = IntPtr.Zero;
        }
    }

    private static NativeMethods.Point Measure(IntPtr dc, string text)
    {
        var rect = default(NativeMethods.Rect);
        _ = DrawText(dc, text, text.Length, ref rect, DtCalcRect | DtSingleLine | DtNoPrefix);
        return new NativeMethods.Point { X = rect.Right, Y = rect.Bottom };
    }

    // GDI leaves alpha at 0: add the border and the anti-aliased rounded shape, with colours premultiplied as layered windows need.
    private static void RoundCorners(Span<int> pixels, int width, int height, int radius, int border)
    {
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var dx = Math.Abs(x + 0.5 - (width / 2.0)) - (width / 2.0) + radius;
                var dy = Math.Abs(y + 0.5 - (height / 2.0)) - (height / 2.0) + radius;
                var distance = Math.Sqrt((Math.Max(dx, 0) * Math.Max(dx, 0)) + (Math.Max(dy, 0) * Math.Max(dy, 0)))
                    + Math.Min(Math.Max(dx, dy), 0) - radius;
                var alpha = Math.Clamp(0.5 - distance, 0, 1);
                var edge = Math.Clamp(distance + border + 0.5, 0, 1);
                ref var pixel = ref pixels[(y * width) + x];
                var color = (int)Math.Round(alpha * 255) << 24;
                for (var shift = 0; shift < 24; shift += 8)
                {
                    var channel = (((pixel >> shift) & 255) * (1 - edge)) + (((Edge >> shift) & 255) * edge);
                    color |= (int)Math.Round(channel * alpha) << shift;
                }

                pixel = color;
            }
        }
    }

    private const int WsExTopMost = 0x00000008;
    private const int WsExTransparent = 0x00000020;
    private const int WsExLayered = 0x00080000;
    private const int WsExNoActivate = 0x08000000;
    private const uint AntialiasedQuality = 4;
    private const uint DtCenter = 0x1;
    private const uint DtSingleLine = 0x20;
    private const uint DtCalcRect = 0x400;
    private const uint DtNoPrefix = 0x800;
    private const uint DtEndEllipsis = 0x8000;

    [DllImport("shcore.dll")]
    private static extern int GetDpiForMonitor(IntPtr monitor, int type, out uint dpiX, out uint dpiY);

    [DllImport("user32.dll", EntryPoint = "CreateWindowExW", CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateWindowEx(int exStyle, string className, string? title, int style, int x, int y, int width, int height, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr param);

    [DllImport("user32.dll")]
    private static extern bool DestroyWindow(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr screenDc, ref NativeMethods.Point at, ref NativeMethods.Point size, IntPtr sourceDc, ref NativeMethods.Point from, int key, ref BlendFunction blend, uint flags);

    [DllImport("user32.dll", EntryPoint = "DrawTextW", CharSet = CharSet.Unicode)]
    private static extern int DrawText(IntPtr dc, string text, int length, ref NativeMethods.Rect rect, uint format);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateCompatibleDC(IntPtr dc);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteDC(IntPtr dc);

    [DllImport("gdi32.dll", EntryPoint = "CreateFontW", CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateFont(int height, int width, int escapement, int orientation, int weight, uint italic, uint underline, uint strikeOut, uint charSet, uint outPrecision, uint clipPrecision, uint quality, uint pitchAndFamily, string face);

    [DllImport("gdi32.dll")]
    private static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr obj);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateDIBSection(IntPtr dc, ref BitmapInfo info, uint usage, out IntPtr bits, IntPtr section, uint offset);

    [DllImport("gdi32.dll")]
    private static extern int SetBkMode(IntPtr dc, int mode);

    [DllImport("gdi32.dll")]
    private static extern uint SetTextColor(IntPtr dc, int color);

    [DllImport("gdi32.dll")]
    private static extern bool GdiFlush();

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfo
    {
        public int Size;
        public int Width;
        public int Height;
        public short Planes;
        public short BitCount;
        public int Compression;
        public int SizeImage;
        public int XPelsPerMeter;
        public int YPelsPerMeter;
        public int ClrUsed;
        public int ClrImportant;
        public int Colors;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BlendFunction
    {
        public byte BlendOp;
        public byte BlendFlags;
        public byte SourceConstantAlpha;
        public byte AlphaFormat;
    }
}
