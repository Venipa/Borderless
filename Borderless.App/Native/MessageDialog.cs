using System.Runtime.InteropServices;

namespace Borderless.App.Native;

/// <summary>Native Win32 message box.</summary>
public static class MessageDialog
{
    private const uint MbOk = 0x0;
    private const uint MbIconError = 0x10;
    private const uint MbIconWarning = 0x30;

    public static void Warning(string text, string caption) => Show(text, caption, MbOk | MbIconWarning);

    public static void Error(string text, string caption) => Show(text, caption, MbOk | MbIconError);

    private static void Show(string text, string caption, uint flags) =>
        _ = MessageBoxW(BorderlessApp.MainWindowHandle, text, caption, flags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int MessageBoxW(IntPtr hWnd, string text, string caption, uint type);
}
