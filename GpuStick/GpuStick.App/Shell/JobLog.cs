namespace GpuStick.App.Shell;

/// <summary>Writes down who used the GPU and when, in log.txt next to the switch.</summary>
/// <param name="folder">The folder of the log.</param>
/// <param name="clock">Gives the time.</param>
internal sealed class JobLog(string folder, TimeProvider clock)
{
    /// <summary>Adds a line. A log that can't be written is no reason to hold up a job.</summary>
    /// <param name="text">What happened.</param>
    public void Write(string text)
    {
        try
        {
            Directory.CreateDirectory(folder);
            File.AppendAllText(Path.Combine(folder, "log.txt"), $"{clock.GetLocalNow().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)}  {text}{Environment.NewLine}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // See the summary.
        }
    }
}
