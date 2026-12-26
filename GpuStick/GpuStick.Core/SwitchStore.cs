namespace GpuStick.Core;

/// <summary>Keeps the switch position in a small file, so it survives a restart. Not thread safe.</summary>
/// <param name="folder">The folder the file lives in.</param>
public sealed class SwitchStore(string folder)
{
    private readonly JsonFile<GpuSwitch> file = new(Path.Combine(folder, "switch.json"));

    /// <summary>
    /// Reads the switch. Without a file it is off. A file that can't be read counts as on: the user may have
    /// claimed the GPU, and asking once too often is better than taking it.
    /// </summary>
    /// <param name="now">The time to use when the file doesn't give one.</param>
    /// <returns>The stored switch.</returns>
    public GpuSwitch Load(DateTimeOffset now)
    {
        if (!file.Exists)
        {
            return new GpuSwitch { IsOn = false, Since = now };
        }

        var stored = file.Read();
        return stored.IsValid ? stored.Value : new GpuSwitch { IsOn = true, Since = now };
    }

    /// <summary>Writes the switch.</summary>
    /// <param name="gpuSwitch">The switch to store.</param>
    /// <returns>A result with a message when it could not be written.</returns>
    public Result Save(GpuSwitch gpuSwitch) => file.Write(gpuSwitch);
}
