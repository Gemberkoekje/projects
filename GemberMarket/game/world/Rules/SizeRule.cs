using GemberMarket.Core.Map;

namespace GemberMarket.Presentation.World.Rules;

/// <summary>
/// One size of place the world can show (world/sizes.json): which map to build and everything that makes a village, a
/// town and a city differ. All sizes are built from the same kit. Lengths in metres.
/// </summary>
internal sealed record SizeRule
{
    /// <summary>The size's id, for <c>--size</c>.</summary>
    public required string Id { get; init; }

    /// <summary>What the demo's button calls it.</summary>
    public required string Name { get; init; }

    /// <summary>Whose map it is: the game's own, or one drawn for looking at.</summary>
    public required SizeMap From { get; init; }

    /// <summary>The map's id.</summary>
    public required string Map { get; init; }

    /// <summary>The area to build; its outline, grown by the margin, chooses what is built.</summary>
    public required string Area { get; init; }

    /// <summary>How far round the area to build.</summary>
    public required double Margin { get; init; }

    /// <summary>How far from the area's edge the fields start.</summary>
    public required double FieldClearance { get; init; }

    /// <summary>The chance of a tree at each spot between the houses and on the grass round them.</summary>
    public required double MeadowTreeChance { get; init; }

    /// <summary>Whether gates stand on the streets into the area, with a walk where there is grass between it and its water.</summary>
    public required bool Gates { get; init; }

    /// <summary>Storeys by lot kind, where they differ from the building kit's.</summary>
    public required IReadOnlyDictionary<LotKind, ValueRange> Floors { get; init; }

    /// <summary>The landmarks that take the place of the kit's houses.</summary>
    public required IReadOnlyList<LandmarkRule> Landmarks { get; init; }

    /// <summary>The file with its placed models, relative to the world folder.</summary>
    public required string Placements { get; init; }

    /// <summary>The file with its views, relative to the world folder.</summary>
    public required string Shots { get; init; }

    /// <summary>The film the demo offers here, an id in world/films/; empty for none.</summary>
    public string Film { get; init; } = "";

    /// <summary>
    /// For a stretch of country and not a place: the file with what it has besides its map, relative to the world folder.
    /// The area is then only the strip that is built round, not a town.
    /// </summary>
    public string Country { get; init; } = "";
}
