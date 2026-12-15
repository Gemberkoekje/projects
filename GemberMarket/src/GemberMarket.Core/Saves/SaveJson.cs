using System.Text.Json;
using GemberMarket.Core.Content;

namespace GemberMarket.Core.Saves;

/// <summary>Writes and reads saves as strict JSON, with the content's converters.</summary>
public static class SaveJson
{
    private static readonly JsonSerializerOptions Options = new(ContentJson.Options) { WriteIndented = true };

    /// <summary>The save as JSON.</summary>
    /// <param name="save">The save.</param>
    /// <returns>Indented JSON.</returns>
    public static string Write(SaveGame save) => JsonSerializer.Serialize(save, Options);

    /// <summary>A save from JSON.</summary>
    /// <param name="json">The JSON.</param>
    /// <returns>The save.</returns>
    public static SaveGame Read(string json) =>
        JsonSerializer.Deserialize<SaveGame>(json, Options) ?? throw new InvalidDataException("The save is empty.");
}
