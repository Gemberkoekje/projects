using System.Text.Json;
using System.Text.Json.Serialization;
using GemberMarket.Core.Game;

namespace GemberMarket.Core.Content;

/// <summary>Reads and writes a <see cref="TimeWindow"/> as "HH:mm-HH:mm".</summary>
public sealed class TimeWindowJsonConverter : JsonConverter<TimeWindow>
{
    /// <inheritdoc />
    public override TimeWindow Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String)
        {
            throw new JsonException("Expected a time window such as \"07:00-11:00\".");
        }

        var text = reader.GetString() ?? "";
        return TimeWindow.TryParse(text, out var window)
            ? window
            : throw new JsonException($"'{text}' is not a time window (HH:mm-HH:mm; start before 24:00, start and end differ).");
    }

    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, TimeWindow value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        writer.WriteStringValue(value.ToString());
    }
}
