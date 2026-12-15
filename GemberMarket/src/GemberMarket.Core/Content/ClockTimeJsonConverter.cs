using System.Text.Json;
using System.Text.Json.Serialization;
using GemberMarket.Core.Game;

namespace GemberMarket.Core.Content;

/// <summary>Reads and writes a <see cref="ClockTime"/> as "HH:mm" or "HH:mm:ss".</summary>
public sealed class ClockTimeJsonConverter : JsonConverter<ClockTime>
{
    /// <inheritdoc />
    public override ClockTime Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String)
        {
            throw new JsonException("Expected a time of day such as \"07:30\".");
        }

        var text = reader.GetString() ?? "";
        return ClockTime.TryParse(text, out var time)
            ? time
            : throw new JsonException($"'{text}' is not a time of day (HH:mm or HH:mm:ss, 00:00 to 24:00).");
    }

    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, ClockTime value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        writer.WriteStringValue(value.ToString());
    }
}
