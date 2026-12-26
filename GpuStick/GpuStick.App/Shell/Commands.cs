namespace GpuStick.App.Shell;

/// <summary>The command line options of the app.</summary>
internal static class Commands
{
    /// <summary>Start without opening the window. Windows uses this at sign-in.</summary>
    public const string InTray = "--tray";

    /// <summary>Ask the running app to close. install.ps1 uses this before it replaces the files.</summary>
    public const string Exit = "--exit";
}
