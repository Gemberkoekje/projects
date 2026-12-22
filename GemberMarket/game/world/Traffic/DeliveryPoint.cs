using GemberMarket.Presentation.World.Buildings;
using GemberMarket.Presentation.World.Rules;
using Godot;

namespace GemberMarket.Presentation.World.Traffic;

/// <summary>Where a store takes its goods in, in the built world: the unloading works towards it.</summary>
/// <param name="Kind">Which kind of place it is.</param>
/// <param name="At">The middle of the threshold.</param>
/// <param name="Outward">The direction out of the building.</param>
/// <param name="Door">The door that opens for the roll cages.</param>
/// <param name="Inside">Where the roll cages are left inside, in the order in which they come in; empty when nobody can look in.</param>
internal sealed record DeliveryPoint(DeliveryPointKind Kind, Vector3 At, Vector3 Outward, IStoreDoor Door, IReadOnlyList<Vector3> Inside);
