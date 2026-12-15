using System.Text.Json;
using System.Text.Json.Serialization;

namespace GemberMarket.Presentation.World.Rules;

/// <summary>Reads and writes a <see cref="ValueRange"/> as [min, max].</summary>
internal sealed class ValueRangeJsonConverter : JsonConverter<ValueRange>
{
    /// <inheritdoc />
    public override ValueRange Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartArray)
        {
            throw new JsonException("Expected a range [min, max].");
        }

        var min = ReadNumber(ref reader);
        var max = ReadNumber(ref reader);
        if (!reader.Read() || reader.TokenType != JsonTokenType.EndArray)
        {
            throw new JsonException("A range has exactly two numbers, [min, max].");
        }

        return new ValueRange(min, max);
    }

    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, ValueRange value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        writer.WriteStartArray();
        writer.WriteNumberValue(value.Min);
        writer.WriteNumberValue(value.Max);
        writer.WriteEndArray();
    }

    private static double ReadNumber(ref Utf8JsonReader reader)
    {
        if (!reader.Read() || reader.TokenType != JsonTokenType.Number)
        {
            throw new JsonException("A range has exactly two numbers, [min, max].");
        }

        return reader.GetDouble();
    }
}
