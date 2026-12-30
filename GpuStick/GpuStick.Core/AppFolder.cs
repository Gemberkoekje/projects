using System.Security.Cryptography;
using System.Text;

namespace GpuStick.Core;

/// <summary>
/// Where the app keeps its files: %USERPROFILE%\.gpustick. Not AppData, because the Claude desktop app gives
/// its sessions a private copy of that. GPUSTICK_HOME points it elsewhere, for trying things out.
/// </summary>
public static class AppFolder
{
    /// <summary>The folder with the switch, the settings and the log.</summary>
    public static string Home { get; } = Environment.GetEnvironmentVariable("GPUSTICK_HOME") is { Length: > 0 } home
        ? Path.GetFullPath(home)
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".gpustick");

    /// <summary>The folder install.ps1 puts the app and the gpu command in.</summary>
    public static string Installed { get; } = Path.Combine(Home, "app");

    /// <summary>The folder with what we need for the second PC: where it is, its key, and its switch.</summary>
    public static string SecondPc { get; } = Path.Combine(Home, "second-pc");

    /// <summary>A name of its own for each home folder, so a test never talks to the real app.</summary>
    public static string Id { get; } = "GpuStick-" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Home.ToUpperInvariant())))[..16];
}
