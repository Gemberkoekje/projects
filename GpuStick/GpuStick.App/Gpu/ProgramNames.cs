using System.Diagnostics;

namespace GpuStick.App.Gpu;

/// <summary>
/// Gives processes the name a person knows them by: "Google Chrome", not "chrome". Looks each process up once.
/// Not thread safe: only the monitor's own loop uses it.
/// </summary>
internal sealed partial class ProgramNames
{
    private const uint QueryLimitedInformation = 0x1000;

    /// <summary>Programs that only run another one; the title of their window says more than their name.</summary>
    private static readonly HashSet<string> Hosts = new(StringComparer.OrdinalIgnoreCase) { "java", "javaw", "dotnet", "python", "pythonw" };

    private Dictionary<int, string> names = [];

    /// <summary>The name of the part of Windows that draws the desktop. It works for all programs, so it is nobody's.</summary>
    public static string Desktop { get; } = Describe(Path.Combine(Environment.SystemDirectory, "dwm.exe"), "dwm");

    /// <summary>Looks up new processes and forgets the ones that are gone, since Windows reuses their ids.</summary>
    /// <param name="processes">The ids of the processes that are there now.</param>
    public void Refresh(IEnumerable<int> processes)
        => names = processes.Distinct().Where(id => id != 0).ToDictionary(id => id, id => names.TryGetValue(id, out var known) ? known : LookUp(id));

    /// <summary>Gives the name of a process.</summary>
    /// <param name="process">The id of the process.</param>
    /// <returns>The name, or an empty string when the process is gone.</returns>
    public string Of(int process) => names.GetValueOrDefault(process, string.Empty);

    private static string LookUp(int id)
    {
        try
        {
            using var process = Process.GetProcessById(id);
            if (Hosts.Contains(process.ProcessName))
            {
                return process.MainWindowTitle.Length > 0 ? process.MainWindowTitle : process.ProcessName;
            }

            var path = PathOf(id);
            if (path.Length == 0)
            {
                // Windows keeps its own processes, such as dwm, closed to us. Their programs are easy to find.
                path = Path.Combine(Environment.SystemDirectory, process.ProcessName + ".exe");
            }

            return Describe(path, process.ProcessName);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or IOException)
        {
            // The process stopped while we looked.
            return string.Empty;
        }
    }

    private static string Describe(string path, string otherwise)
    {
        var description = File.Exists(path) ? FileVersionInfo.GetVersionInfo(path).FileDescription?.Trim() : string.Empty;
        return string.IsNullOrEmpty(description) ? otherwise : description;
    }

    /// <summary>Gives the path of a program. Process.MainModule needs more rights than many programs allow.</summary>
    private static string PathOf(int id)
    {
        var process = OpenProcess(QueryLimitedInformation, false, id);
        if (process == 0)
        {
            return string.Empty;
        }

        try
        {
            var buffer = new char[1024];
            var length = buffer.Length;
            return QueryFullProcessImageName(process, 0, buffer, ref length) ? new string(buffer, 0, length) : string.Empty;
        }
        finally
        {
            _ = CloseHandle(process);
        }
    }

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, int id);

    [LibraryImport("kernel32.dll", EntryPoint = "QueryFullProcessImageNameW", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool QueryFullProcessImageName(nint process, uint flags, [Out] char[] path, ref int length);

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseHandle(nint handle);
}
