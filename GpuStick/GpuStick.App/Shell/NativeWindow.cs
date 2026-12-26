namespace GpuStick.App.Shell;

/// <summary>The few window functions of Windows that WPF doesn't offer.</summary>
internal static partial class NativeWindow
{
    private const int CornerPreference = 33;

    /// <summary>Gives a window without a frame the rounded corners of Windows 11. Older versions ignore it.</summary>
    /// <param name="window">The handle of the window.</param>
    public static void RoundCorners(nint window)
    {
        var round = 2;
        _ = DwmSetWindowAttribute(window, CornerPreference, ref round, sizeof(int));
    }

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool DestroyIcon(nint icon);

    [LibraryImport("dwmapi.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int DwmSetWindowAttribute(nint window, int attribute, ref int value, int size);
}
