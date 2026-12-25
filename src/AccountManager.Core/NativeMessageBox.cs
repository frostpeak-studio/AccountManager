using System.Runtime.InteropServices;

namespace AccountManager.Core;

internal static partial class NativeMessageBox
{
    private const uint MbOk = 0x00000000;
    private const uint MbIconError = 0x00000010;
    private const uint MbIconInformation = 0x00000040;

    [LibraryImport("user32.dll", EntryPoint = "MessageBoxW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int MessageBoxW(IntPtr hWnd, string text, string caption, uint type);

    public static void ShowInfo(string message, string title) =>
        Show(message, title, MbOk | MbIconInformation);

    public static void ShowError(string message, string title) =>
        Show(message, title, MbOk | MbIconError);

    private static void Show(string message, string title, uint flags)
    {
        if (!OperatingSystem.IsWindows())
        {
            Console.Error.WriteLine($"[{title}] {message}");
            return;
        }

        if (!Environment.UserInteractive)
        {
            return;
        }

        _ = MessageBoxW(IntPtr.Zero, message, title, flags);
    }
}
