namespace GpuStick.Cli;

/// <summary>Where our output goes.</summary>
internal static partial class Output
{
    private const int StandardOutput = -11;
    private const int StandardError = -12;

    /// <summary>Tells whether output and errors go to the same place, as with 2>&amp;1.</summary>
    /// <returns>True when they do.</returns>
    public static bool IsMerged() => CompareObjectHandles(GetStdHandle(StandardOutput), GetStdHandle(StandardError));

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint GetStdHandle(int which);

    [LibraryImport("kernelbase.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CompareObjectHandles(nint one, nint other);
}
