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

    /// <summary>The height of the eaves: the ground floor and the floors above it.</summary>
    public float Eaves => GroundFloorHeight + ((Floors - 1) * FloorHeight);

    /// <summary>
    /// Picks a style by the lot kind's rules, with the given random stream; walls and roofs carry their finish from
    /// <paramref name="finishes"/> (kit/buildings.json): brick walls, tiled pitched roofs and gravel flat roofs unless
    /// it says otherwise.
    /// </summary>
    public static BuildingStyle Choose(LotRules rules, StableRandom random, IReadOnlyDictionary<string, Finish> finishes)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(random);
        ArgumentNullException.ThrowIfNull(finishes);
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
            Wall = Finished(random.Pick(rules.Walls), random.Range(0.94, 1.06), finishes, Finish.Brick),
            Trim = Palette.Parse(random.Pick(rules.Trims)),
            RoofColour = roof == RoofType.Flat
                ? FinishTag.With(Palette.Shade(Palette.Parse(random.Pick(rules.RoofColours)), random.Range(0.92, 1.08)), Finish.Gravel)
                : Finished(random.Pick(rules.RoofColours), random.Range(0.92, 1.08), finishes, Finish.Tile),
            Door = Palette.Parse(random.Pick(rules.Doors)),
            Shop = Palette.Parse(random.Pick(rules.Shops)),
            HoistBeam = random.Chance(rules.HoistBeam),
            Dormer = random.Chance(rules.Dormers),
            Awning = random.Chance(rules.Awnings),
            Shutters = random.Chance(rules.Shutters),
            SideWindows = random.Chance(rules.SideWindows),
        };
    }

    // A colour from the kit, shaded, carrying the finish the kit names for it or the default.
    private static Color Finished(string colour, float shade, IReadOnlyDictionary<string, Finish> finishes, Finish otherwise) =>
        FinishTag.With(Palette.Shade(Palette.Parse(colour), shade), finishes.TryGetValue(colour, out var finish) ? finish : otherwise);

    // Weighted choices in enum order, so the result doesn't depend on the JSON's key order.
    private static List<KeyValuePair<T, double>> Sorted<T>(IReadOnlyDictionary<T, double> weights)
        where T : struct, Enum =>
        weights.OrderBy(w => w.Key).ToList();
}
