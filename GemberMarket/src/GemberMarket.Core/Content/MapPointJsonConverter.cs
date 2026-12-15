using System.Text.Json;
using System.Text.Json.Serialization;
using GemberMarket.Core.Map;

namespace GemberMarket.Core.Content;

/// <summary>Reads and writes a <see cref="MapPoint"/> as [x, y] in metres.</summary>
public sealed class MapPointJsonConverter : JsonConverter<MapPoint>
{
    /// <inheritdoc />
    public override MapPoint Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartArray)
        {
            throw new JsonException("Expected a point [x, y].");
        }

        var x = ReadNumber(ref reader);
        var y = ReadNumber(ref reader);
        if (!reader.Read() || reader.TokenType != JsonTokenType.EndArray)
        {
            throw new JsonException("A point has exactly two numbers, [x, y].");
        }

        return new MapPoint(x, y);
    }

    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, MapPoint value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        writer.WriteStartArray();
        writer.WriteNumberValue(value.X);
        writer.WriteNumberValue(value.Y);
        writer.WriteEndArray();
    }

    private static double ReadNumber(ref Utf8JsonReader reader)
    {
        if (!reader.Read() || reader.TokenType != JsonTokenType.Number)
        {
            throw new JsonException("A point has exactly two numbers, [x, y].");
        }

        return reader.GetDouble();
    }
}
