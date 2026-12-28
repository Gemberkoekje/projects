using System.Text.Json.Serialization;

namespace GpuStick.Core.Line;

/// <summary>Identifies a Claude session.</summary>
/// <param name="Value">The value, as Claude Code gives it.</param>
public readonly record struct SessionId(string Value)
{
    /// <summary>Whether there is a session: something else can start the gpu command too.</summary>
    [JsonIgnore]
    public bool IsKnown => !string.IsNullOrEmpty(Value);
}
