using System.Text.Json;
using System.Text.Json.Serialization;

namespace GemberFit.Api.Contracts;

/// <summary>The JSON the phone and the API speak: camelCase names, enums as camelCase text.</summary>
public static class ApiJson
{
    /// <summary>Applies the settings.</summary>
    /// <param name="options">The serializer options to change.</param>
    public static void Configure(JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        options.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));

        // The record's "type" may come anywhere in the object, not only first.
        options.AllowOutOfOrderMetadataProperties = true;
    }
}
