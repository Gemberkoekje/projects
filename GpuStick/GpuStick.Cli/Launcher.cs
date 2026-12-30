using System.ComponentModel;
using System.Diagnostics;

namespace GpuStick.Cli;

/// <summary>Starts the command. It shares our input and output, so the session sees it as if it ran it itself.</summary>
internal static class Launcher
{
    /// <summary>Starts a command.</summary>
    /// <param name="process">The process to start it in.</param>
    /// <param name="command">The program and its arguments.</param>
    /// <param name="hasInput">Whether it gets our input. Otherwise it gets none, so it can't wait for an answer.</param>
    /// <returns>False when there is no such program.</returns>
    public static bool Start(Process process, IReadOnlyList<string> command, bool hasInput)
    {
        process.StartInfo = Describe(command);
        process.StartInfo.RedirectStandardInput = !hasInput;
        try
        {
            return process.Start();
        }
        catch (Exception ex) when (ex is Win32Exception or FileNotFoundException)
        {
            return false;
        }
    }

    /// <summary>Finds a program like a shell does, scripts such as npm.cmd included. Windows itself only looks for .exe files.</summary>
    /// <param name="program">Its name or path.</param>
    /// <returns>Its full path, or what was given when there is no such program.</returns>
    public static string Find(string program)
    {
        string[] extensions = [string.Empty, ".exe", ".cmd", ".bat", ".ps1"];
        var folders = program.IndexOfAny(['/', '\\']) >= 0
            ? [Environment.CurrentDirectory]
            : (Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries).Append(Environment.CurrentDirectory);

        // A file without an extension is a script for another shell, which Windows can't start.
        return folders
            .SelectMany(f => extensions, (f, e) => Path.GetFullPath(Path.Combine(f, program + e)))
            .Where(f => Path.HasExtension(f) && File.Exists(f))
            .FirstOrDefault(program);
    }

    private static ProcessStartInfo Describe(IReadOnlyList<string> command)
    {
        var program = Find(command[0]);
        return program.EndsWith(".ps1", StringComparison.OrdinalIgnoreCase)
            ? new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"), ["-NoProfile", "-ExecutionPolicy", "Bypass", "-File", program, .. command.Skip(1)])
            : new ProcessStartInfo(program, command.Skip(1));
    }
}
