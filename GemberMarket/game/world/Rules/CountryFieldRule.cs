namespace GemberMarket.Presentation.World.Rules;

/// <summary>The fields of a stretch of country: a turned grid between ditches. Lengths in metres, chances 0-1.</summary>
internal sealed record CountryFieldRule
{
    /// <summary>How far the grid is turned, in degrees.</summary>
    public required double Turn { get; init; }

    /// <summary>Width of a field, across its rows.</summary>
    public required double Width { get; init; }

    /// <summary>Length of a field, along its rows.</summary>
    public required double Length { get; init; }

    /// <summary>Width of the ditches between fields and beside the roads; 0 for none, as on high sand.</summary>
    public required double Ditch { get; init; }

    /// <summary>How far, as a share of a field's length, one column of fields may be shifted against the next.</summary>
    public double Wild { get; init; }

    /// <summary>Chance a field has a crop.</summary>
    public double Crops { get; init; }

    /// <summary>Chance a field has flowering bulbs; the rest is grass.</summary>
    public double Bulbs { get; init; }
}
