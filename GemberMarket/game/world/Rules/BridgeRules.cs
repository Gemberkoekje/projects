namespace GemberMarket.Presentation.World.Rules;

/// <summary>Brick arch bridges where streets cross water. Lengths in metres.</summary>
internal sealed record BridgeRules
{
    /// <summary>Footway on each side of the carriageway.</summary>
    public required double Footway { get; init; }

    /// <summary>How far the bridge reaches onto the bank at each end.</summary>
    public required double Landing { get; init; }

    /// <summary>Height of the parapets above the deck, in metres.</summary>
    public required double ParapetHeight { get; init; }

    /// <summary>Thickness of the parapets, in metres.</summary>
    public required double ParapetWidth { get; init; }

    /// <summary>The widest single arch; wider water gets several.</summary>
    public required double MaxArch { get; init; }

    /// <summary>The width of a pier between arches.</summary>
    public required double Pier { get; init; }

    /// <summary>Brick colour.</summary>
    public required string Brick { get; init; }

    /// <summary>Copings and string course.</summary>
    public required string Stone { get; init; }
}
