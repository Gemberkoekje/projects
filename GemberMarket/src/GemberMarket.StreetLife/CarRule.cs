namespace GemberMarket.StreetLife;

/// <summary>A kind of car.</summary>
public sealed record CarRule
{
    /// <summary>Its model, an id in kit/models.json.</summary>
    public required string Model { get; init; }

    /// <summary>How common it is, against the others.</summary>
    public required double Weight { get; init; }

    /// <summary>Its length in metres.</summary>
    public required double Length { get; init; }

    /// <summary>Its width in metres, without the mirrors.</summary>
    public required double Width { get; init; }

    /// <summary>The distance between its axles in metres; they lie as far before its middle as behind it.</summary>
    public required double WheelBase { get; init; }

    /// <summary>Its colours.</summary>
    public required IReadOnlyList<string> Paints { get; init; }
}
