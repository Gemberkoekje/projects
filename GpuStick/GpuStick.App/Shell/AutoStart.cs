using Microsoft.Win32;

namespace GpuStick.App.Shell;

/// <summary>
/// Starts the app when the user signs in to Windows. On unless the user turned it off in the tray menu;
/// that choice is a marker file next to the switch.
/// </summary>
internal static class AutoStart
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "GpuStick";

    private static readonly string TurnedOff = Path.Combine(AppFolder.Home, "no-autostart");

    /// <summary>Whether the user wants the app to start with Windows.</summary>
    public static bool IsOn => !File.Exists(TurnedOff);

    /// <summary>Only the installed app registers itself: a build in bin\ comes and goes.</summary>
    public static bool IsAvailable => string.Equals(Path.GetDirectoryName(Environment.ProcessPath), AppFolder.Installed, StringComparison.OrdinalIgnoreCase);

    /// <summary>Remembers the choice and carries it out.</summary>
    /// <param name="on">Whether to start with Windows.</param>
    public static void Turn(bool on)
    {
        if (on)
        {
            File.Delete(TurnedOff);
        }
        else
        {
            Directory.CreateDirectory(AppFolder.Home);
            File.WriteAllText(TurnedOff, "Delete this file to let GPU Stick start with Windows again.");
        }

        Apply();
    }

    /// <summary>Makes the registration in Windows match the choice. Does nothing for a build in bin\.</summary>
    public static void Apply()
    {
        if (!IsAvailable)
        {
            return;
        }

        using var run = Registry.CurrentUser.CreateSubKey(RunKey);
        if (IsOn)
        {
            run.SetValue(ValueName, $"\"{Environment.ProcessPath}\" {Commands.InTray}");
        }
        else
        {
            run.DeleteValue(ValueName, throwOnMissingValue: false);
        }
    }
}
