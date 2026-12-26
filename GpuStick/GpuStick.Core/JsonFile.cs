using System.Text.Json;

namespace GpuStick.Core;

/// <summary>One value in one small JSON file. Not thread safe.</summary>
/// <typeparam name="T">The type of the value.</typeparam>
/// <param name="path">The path of the file. Its folder is created on the first write.</param>
internal sealed class JsonFile<T>(string path)
{
    /// <summary>Whether something was written before.</summary>
    public bool Exists => File.Exists(path);

    /// <summary>Reads the value.</summary>
    /// <returns>The value, or a message when the file is missing or damaged.</returns>
    public Result<T> Read()
    {
        try
        {
            return JsonSerializer.Deserialize<T>(File.ReadAllText(path)) is { } value
                ? Result.For(value)
                : Result.WithMessages<T>(ValidationMessage.Error($"{path} is empty."));
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            return Result.WithMessages<T>(ValidationMessage.Error($"Can't read {path}: {ex.Message}"));
        }
    }

    /// <summary>Writes the value. The old file stays intact until the new one is complete.</summary>
    /// <param name="value">The value to write.</param>
    /// <returns>A result with a message when the file could not be written.</returns>
    public Result Write(T value)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path) ?? string.Empty);
            var draft = path + ".new";
            File.WriteAllText(draft, JsonSerializer.Serialize(value));
            File.Move(draft, path, overwrite: true);
            return Result.OK;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Result.WithMessages(ValidationMessage.Error($"Can't save your choice: {ex.Message}"));
        }
    }
}
