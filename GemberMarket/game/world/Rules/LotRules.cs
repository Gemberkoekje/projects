using GemberMarket.Core.Map;

namespace GemberMarket.Presentation.World.Rules;

/// <summary>
/// How the building kit fills one kind of lot (kit/buildings.json): the widths a lot's row is split into,
/// heights, the parts to choose from with their weights, and the palettes. Lengths in metres, angles in degrees.
/// </summary>
internal sealed record LotRules
{
    /// <summary>The lot kind these rules build.</summary>
    public required LotKind Kind { get; init; }

    /// <summary>Width of one building along the street.</summary>
    public required ValueRange Width { get; init; }

    /// <summary>Depth of a building from its front, at most the lot's depth; the rest of the lot is garden.</summary>
    public required ValueRange Depth { get; init; }

    /// <summary>Storeys including the ground floor, whole numbers.</summary>
    public required ValueRange Floors { get; init; }

    /// <summary>Height of the ground floor, in metres.</summary>
    public required ValueRange GroundFloorHeight { get; init; }

    /// <summary>Height of each upper floor, in metres.</summary>
    public required ValueRange FloorHeight { get; init; }

    /// <summary>How many buildings in a row share one style, as a terrace built at once does.</summary>
    public required ValueRange GroupSize { get; init; }

    /// <summary>One column of windows per this many metres of front.</summary>
    public required double BayWidth { get; init; }

    /// <summary>Width of upper-floor windows, in metres.</summary>
    public required ValueRange WindowWidth { get; init; }

    /// <summary>Window height as a share of the floor height.</summary>
    public required double WindowHeight { get; init; }

    /// <summary>Weights of the roof shapes.</summary>
    public required IReadOnlyDictionary<RoofType, double> Roofs { get; init; }

    /// <summary>Roof pitch, in degrees.</summary>
    public required ValueRange RoofPitch { get; init; }

    /// <summary>Front gables to choose from when the roof is a <see cref="RoofType.FrontGable"/>.</summary>
    public required IReadOnlyDictionary<GableType, double> Gables { get; init; }

    /// <summary>Weights of what the ground floor holds.</summary>
    public required IReadOnlyDictionary<GroundFloorType, double> GroundFloors { get; init; }

    /// <summary>Wall colours; each building picks one.</summary>
    public required IReadOnlyList<string> Walls { get; init; }

    /// <summary>Window frames, cornices, copings.</summary>
    public required IReadOnlyList<string> Trims { get; init; }

    /// <summary>Roof colours; each building picks one.</summary>
    public required IReadOnlyList<string> RoofColours { get; init; }

    /// <summary>Front doors and shutters.</summary>
    public required IReadOnlyList<string> Doors { get; init; }

    /// <summary>Shop fronts, fascias and awnings.</summary>
    public required IReadOnlyList<string> Shops { get; init; }

    /// <summary>Chance of a hoist beam at the top of a front gable.</summary>
    public required double HoistBeam { get; init; }

    /// <summary>Chance of a dormer on a front roof slope.</summary>
    public required double Dormers { get; init; }

    /// <summary>Chance of an awning over a shop front.</summary>
    public required double Awnings { get; init; }

    /// <summary>Chance of shutters beside the ground floor's windows.</summary>
    public required double Shutters { get; init; }

    /// <summary>Chance of flowers in boxes under the first floor's windows.</summary>
    public required double WindowBoxes { get; init; }

    /// <summary>Chance of windows in a row's exposed end walls.</summary>
    public required double SideWindows { get; init; }
}
