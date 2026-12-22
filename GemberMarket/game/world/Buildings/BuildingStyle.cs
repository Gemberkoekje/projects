using GemberMarket.Presentation.World.Geometry;
using GemberMarket.Presentation.World.Rules;
using Godot;

namespace GemberMarket.Presentation.World.Buildings;

/// <summary>The choices the kit made for one building, or for a group of buildings built as one.</summary>
internal sealed record BuildingStyle
{
    /// <summary>Storeys, the ground floor included.</summary>
    public required int Floors { get; init; }

    /// <summary>Height of the ground floor, in metres.</summary>
    public required float GroundFloorHeight { get; init; }

    /// <summary>Height of each upper floor, in metres.</summary>
    public required float FloorHeight { get; init; }

    /// <summary>How deep the building is from its front, in metres.</summary>
    public required float Depth { get; init; }

    /// <summary>The roof shape.</summary>
    public required RoofType Roof { get; init; }

    /// <summary>The front gable, for front-gabled roofs.</summary>
    public required GableType Gable { get; init; }

    /// <summary>What the ground floor holds.</summary>
    public required GroundFloorType GroundFloor { get; init; }

    /// <summary>The roof's pitch in degrees.</summary>
    public required float Pitch { get; init; }

    /// <summary>Width of the upper-floor windows, in metres.</summary>
    public required float WindowWidth { get; init; }

    /// <summary>Brick or render colour.</summary>
    public required Color Wall { get; init; }

    /// <summary>Window frames, cornices and copings.</summary>
    public required Color Trim { get; init; }

    /// <summary>Tiles or slate.</summary>
    public required Color RoofColour { get; init; }

    /// <summary>Front door colour.</summary>
    public required Color Door { get; init; }

    /// <summary>Shop front and awning colour.</summary>
    public required Color Shop { get; init; }

    /// <summary>Whether the gable has a hoist beam and loft door.</summary>
    public required bool HoistBeam { get; init; }

    /// <summary>Whether a side-gabled roof has a dormer.</summary>
    public required bool Dormer { get; init; }

    /// <summary>Whether the shop front has an awning.</summary>
    public required bool Awning { get; init; }

    /// <summary>Whether ground-floor windows have shutters.</summary>
    public required bool Shutters { get; init; }

    /// <summary>Whether an exposed end wall has windows.</summary>
    public required bool SideWindows { get; init; }

    /// <summary>
    /// The height of the eaves: the ground floor and the floors above it. A store with nothing above it gets some
    /// brickwork over its fascia, which would otherwise share its place with the edge of the roof.
    /// </summary>
    public float Eaves => GroundFloorHeight + ((Floors - 1) * FloorHeight) + (Floors == 1 && GroundFloor == GroundFloorType.Store ? OverFascia : 0);

    private const float OverFascia = 0.95f;

    /// <summary>Picks a style by the lot kind's rules, with the given random stream.</summary>
    public static BuildingStyle Choose(LotRules rules, StableRandom random)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(random);
        var roof = random.Weighted(Sorted(rules.Roofs));
        return new BuildingStyle
        {
            Floors = random.Between((int)rules.Floors.Min, (int)rules.Floors.Max),
            GroundFloorHeight = random.Range(rules.GroundFloorHeight.Min, rules.GroundFloorHeight.Max),
            FloorHeight = random.Range(rules.FloorHeight.Min, rules.FloorHeight.Max),
            Depth = random.Range(rules.Depth.Min, rules.Depth.Max),
            Roof = roof,
            Gable = roof == RoofType.FrontGable ? random.Weighted(Sorted(rules.Gables)) : GableType.None,
            GroundFloor = random.Weighted(Sorted(rules.GroundFloors)),
            Pitch = random.Range(rules.RoofPitch.Min, rules.RoofPitch.Max),
            WindowWidth = random.Range(rules.WindowWidth.Min, rules.WindowWidth.Max),
            Wall = Palette.Shade(Palette.Parse(random.Pick(rules.Walls)), random.Range(0.94, 1.06)),
            Trim = Palette.Parse(random.Pick(rules.Trims)),
            RoofColour = RoofColourOf(roof, rules, random),
            Door = Palette.Parse(random.Pick(rules.Doors)),
            Shop = Palette.Parse(random.Pick(rules.Shops)),
            HoistBeam = random.Chance(rules.HoistBeam),
            Dormer = random.Chance(rules.Dormers),
            Awning = random.Chance(rules.Awnings),
            Shutters = random.Chance(rules.Shutters),
            SideWindows = random.Chance(rules.SideWindows),
        };
    }

    // A flat roof can't be tiled: where the pick is a tile's red, it gets gravel instead.
    private static Color RoofColourOf(RoofType roof, LotRules rules, StableRandom random)
    {
        var picked = Palette.Parse(random.Pick(rules.RoofColours));
        var tiled = roof == RoofType.Flat && picked.R > picked.B * 1.35f;
        return Palette.Shade(tiled ? new Color(0.57f, 0.55f, 0.51f) : picked, random.Range(0.92, 1.08));
    }

    // Weighted choices in enum order, so the result doesn't depend on the JSON's key order.
    private static List<KeyValuePair<T, double>> Sorted<T>(IReadOnlyDictionary<T, double> weights)
        where T : struct, Enum =>
        weights.OrderBy(w => w.Key).ToList();
}
