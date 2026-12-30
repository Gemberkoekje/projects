namespace GpuStick.Core.Second;

/// <summary>Reads which second PC there is, from pc.json. Whoever sets it up makes that file; the app only reads it.</summary>
/// <param name="folder">The folder the file lives in.</param>
public sealed class SecondPcStore(string folder)
{
    private readonly string path = Path.Combine(folder, "pc.json");

    /// <summary>Whether there is a second PC at all.</summary>
    public bool Exists => File.Exists(path);

    /// <summary>The path of the file with the key of the second PC.</summary>
    public string KnownHosts { get; } = Path.Combine(folder, "known_hosts");

    /// <summary>Reads it.</summary>
    /// <returns>The second PC, or a message when the file is missing, damaged or incomplete.</returns>
    public Result<SecondPc> Load()
    {
        var stored = new JsonFile<SecondPc>(path).Read();
        return stored.IsValid && Array.Exists([stored.Value.Address, stored.Value.Account, stored.Value.Key], string.IsNullOrWhiteSpace)
            ? Result.WithMessages<SecondPc>(ValidationMessage.Error($"{path} needs an Address, an Account and a Key."))
            : stored;
    }
}
