namespace GemberMarket.Presentation.World.Rules;

/// <summary>One decorative car model (kit/traffic.json), built in code: its shape and size in metres.</summary>
internal sealed record CarModelRules
{
    /// <summary>Unique within the file.</summary>
    public required string Id { get; init; }

    /// <summary>The body shape.</summary>
    public required CarShape Shape { get; init; }

    /// <summary>Bumper to bumper.</summary>
    public required double Length { get; init; }

    /// <summary>Across the body, without mirrors.</summary>
    public required double Width { get; init; }

    /// <summary>Ground to roof.</summary>
    public required double Height { get; init; }

    /// <summary>How often it appears, relative to the others.</summary>
    public required double Weight { get; init; }
}
