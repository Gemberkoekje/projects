using GemberMarket.Presentation.World.Geometry;
using GemberMarket.Presentation.World.Rules;
using Godot;

namespace GemberMarket.Presentation.World.Buildings;

/// <summary>The back of a store that takes its goods in there, and where the van stands to be unloaded.</summary>
/// <param name="LotId">The store's lot.</param>
/// <param name="Frame">The back wall: origin at its bottom-left corner seen from behind, n away from the building.</param>
/// <param name="Width">The back wall's width in metres.</param>
/// <param name="Rule">What world/deliveries.json says about it.</param>
internal sealed record StoreBackPlan(string LotId, FacadeFrame Frame, float Width, DeliveryPointRule Rule)
{
    /// <summary>The doorway's width.</summary>
    public const float DoorWidth = 2.6f;

    /// <summary>The doorway's height.</summary>
    public const float DoorHeight = 2.7f;

    /// <summary>How far the room behind the door reaches to either side of the door's middle, and into the building.</summary>
    public const float RoomHalf = 3.6f;

    /// <summary>How deep that room is.</summary>
    public const float RoomDepth = 5.2f;

    /// <summary>The middle of the roller door, from the wall's left end.</summary>
    public float DoorMiddle => (Width / 2) + (float)Rule.Door;

    /// <summary>The middle of the staff's door, on the side of the roller door with the most wall.</summary>
    public float StaffDoor => DoorMiddle + (DoorMiddle < Width / 2 ? 3.3f : -3.3f);

    /// <summary>The doorway in the building's wall.</summary>
    public WallHole Hole => new(Frame, DoorMiddle - (DoorWidth / 2), DoorMiddle + (DoorWidth / 2), DoorHeight);

    /// <summary>The middles of the docks, from the wall's left end.</summary>
    public IEnumerable<float> Docks => Rule.Docks.Select(d => (Width / 2) + (float)d);

    /// <summary>Where the van's middle stands on the map.</summary>
    public Vector2 VanAt => Flat(Frame.At((Width / 2) + (float)Rule.Van[0], 0, (float)Rule.Van[1]));

    /// <summary>The way the van looks there.</summary>
    public Vector2 VanFacing
    {
        get
        {
            var angle = Mathf.DegToRad((float)Rule.Facing);
            return Flat((Frame.N * MathF.Cos(angle)) + (Frame.U * MathF.Sin(angle))).Normalized();
        }
    }

    /// <summary>Where the roll cages are left inside, in the order in which they come in: along the room's back wall, out of each other's way.</summary>
    public IReadOnlyList<Vector3> Inside =>
        new[] { (-2.5f, 4.3f), (2.5f, 4.3f), (-1.3f, 4.3f), (1.3f, 4.3f), (0f, 4.3f) }.Select(p => Frame.At(DoorMiddle + p.Item1, 0, -p.Item2)).ToList();

    private static Vector2 Flat(Vector3 at) => new(at.X, at.Z);
}
