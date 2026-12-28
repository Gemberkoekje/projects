namespace GpuStick.Cli;

/// <summary>The exit codes of the gpu command itself. Otherwise it gives that of the command it ran.</summary>
internal static class ExitCodes
{
    /// <summary>All went well.</summary>
    public const int Ok = 0;

    /// <summary>For "gpu watch": a job is late. Claude Code wakes the session on exactly this code.</summary>
    public const int Late = 2;

    /// <summary>The arguments make no sense.</summary>
    public const int Usage = 64;

    /// <summary>The user has the GPU or the memory, or the app isn't running: ask the user.</summary>
    public const int AskUser = 75;

    /// <summary>The command could not be started.</summary>
    public const int NotFound = 127;
}
