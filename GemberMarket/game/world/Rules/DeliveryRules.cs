namespace GemberMarket.Presentation.World.Rules;

/// <summary>
/// A feed van at a store (world/street.json): it pulls in to the kerb on the store's side, its brake lights and
/// hazard lights show, its rear doors open (Q49) and the driver wheels the roll cages in and the empty ones back.
/// Distances in metres, times in game seconds unless said otherwise.
/// </summary>
internal sealed record DeliveryRules
{
    /// <summary>How far the van moves towards the kerb to stop.</summary>
    public required double PullOver { get; init; }

    /// <summary>Over how much road it moves in, and out again when it leaves.</summary>
    public required double PullDistance { get; init; }

    /// <summary>How far the rear door on the kerb side opens, in degrees (Q49).</summary>
    public required double DoorAngle { get; init; }

    /// <summary>How far the rear door on the traffic side opens, in degrees: folded back along the side, out of the way.</summary>
    public required double DoorFold { get; init; }

    /// <summary>How long the doors take to open or close.</summary>
    public required double DoorSeconds { get; init; }

    /// <summary>The lit brake lights' colour.</summary>
    public required string BrakeLight { get; init; }

    /// <summary>The lit hazard lights' colour.</summary>
    public required string Hazard { get; init; }

    /// <summary>One on-and-off of the hazard lights, in real seconds.</summary>
    public required double Blink { get; init; }

    /// <summary>The driver's walking speed with a roll cage, in m/s.</summary>
    public required double Walk { get; init; }

    /// <summary>How long a roll cage takes to come out of the van or go back in.</summary>
    public required double Load { get; init; }

    /// <summary>How long the driver stays inside the store with each cage.</summary>
    public required double Inside { get; init; }

    /// <summary>The cages the van brings, in the order they come out; each goes back empty.</summary>
    public required IReadOnlyList<CargoLoad> Cages { get; init; }

    /// <summary>The driver's shirt (livery).</summary>
    public required string CrewShirt { get; init; }

    /// <summary>The driver's trousers (livery).</summary>
    public required string CrewTrousers { get; init; }
}
