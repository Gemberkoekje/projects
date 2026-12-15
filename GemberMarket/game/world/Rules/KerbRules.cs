namespace GemberMarket.Presentation.World.Rules;

/// <summary>The raised kerb between carriageway and pavement.</summary>
internal sealed record KerbRules
{
    /// <summary>Kerbstone colour.</summary>
    public required string Colour { get; init; }

    /// <summary>Width of a kerbstone, in metres.</summary>
    public required double Width { get; init; }

    /// <summary>Height of a kerb above the carriageway, in metres.</summary>
    public required double Height { get; init; }
}
