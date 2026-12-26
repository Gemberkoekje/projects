namespace GpuStick.Core;

/// <summary>Keeps the programs the user answered "Not me" for. Not thread safe.</summary>
/// <param name="folder">The folder the file lives in.</param>
public sealed class NotMeStore(string folder)
{
    private readonly JsonFile<string[]> file = new(Path.Combine(folder, "not-me.json"));

    /// <summary>Reads the programs. A missing or damaged file gives none, so the app asks again.</summary>
    /// <returns>The names of the programs.</returns>
    public IReadOnlyList<string> Load()
    {
        var stored = file.Read();
        return stored.IsValid ? stored.Value : [];
    }

    /// <summary>Writes the programs.</summary>
    /// <param name="programs">The names of the programs.</param>
    /// <returns>A result with a message when they could not be written.</returns>
    public Result Save(IEnumerable<string> programs) => file.Write([.. programs]);
}
