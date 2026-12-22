using GemberMarket.Presentation.World.Geometry;

namespace GemberMarket.Presentation.World.Buildings;

/// <summary>
/// A store's ground floor, which the building kit leaves to the store-front modules
/// (<see cref="StoreFrontBuilder"/>), and where the modules go: a pilaster at each end, between them the door bay near
/// the middle with as many display bays either side as fit, stretched to fill the front. A front too narrow for a
/// single display bay gets a wider door bay.
/// </summary>
/// <param name="LotId">The store's lot.</param>
/// <param name="Frame">The facade: origin at its bottom-left corner seen from the street, n out towards the street.</param>
/// <param name="Width">The facade's width in metres.</param>
/// <param name="Height">The ground floor's height in metres.</param>
/// <param name="Mirrored">Whether the building is mirrored: the door sits right of the middle and the hanging sign at the right end.</param>
internal sealed record StoreFrontPlan(string LotId, FacadeFrame Frame, float Width, float Height, bool Mirrored)
{
    /// <summary>The end pilasters' width, as tools/blender/store_front.py builds them.</summary>
    public const float Pilaster = 0.5f;

    /// <summary>The display bay's width before stretching.</summary>
    public const float UsualBay = 2.6f;

    /// <summary>The door bay's width before stretching.</summary>
    public const float UsualDoor = 3.4f;

    // The hole for the lobby: a little inside the lobby's own walls (store_front.py: 2.45 m either side, 2.75 m high).
    private const float LobbyHalf = 2.40f;
    private const float LobbyTop = 2.70f;

    /// <summary>How many display bays there are.</summary>
    public int Bays => Math.Max(0, (int)Math.Round((Width - (2 * Pilaster) - UsualDoor) / UsualBay));

    /// <summary>A display bay's width.</summary>
    public float BayWidth => Bays == 0 ? 0 : (Width - (2 * Pilaster) - UsualDoor) / Bays;

    /// <summary>The door bay's width.</summary>
    public float DoorWidth => Bays == 0 ? Width - (2 * Pilaster) : UsualDoor;

    /// <summary>Where the door bay starts, from the left.</summary>
    public float DoorLeft => Pilaster + (LeftBays * BayWidth);

    /// <summary>The middle of the entrance, from the left.</summary>
    public float DoorMiddle => DoorLeft + (DoorWidth / 2);

    /// <summary>The doorway in the building's wall, for the lobby behind the sliding doors.</summary>
    public WallHole Hole => new(Frame, DoorMiddle - LobbyHalf, DoorMiddle + LobbyHalf, LobbyTop * Height / StoreFrontBuilder.ModuleHeight);

    private int LeftBays => Mirrored ? Bays - (Bays / 2) : Bays / 2;

    /// <summary>Where a display bay starts, from the left.</summary>
    /// <param name="index">The bay, counted from the left.</param>
    /// <returns>The distance in metres.</returns>
    public float BayAt(int index) => Pilaster + (index * BayWidth) + (index >= LeftBays ? DoorWidth : 0);
}
