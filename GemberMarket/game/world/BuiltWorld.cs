using GemberMarket.Core.Map;
using GemberMarket.Presentation.World.Buildings;
using GemberMarket.Presentation.World.Countryside;
using GemberMarket.Presentation.World.Props;
using GemberMarket.Presentation.World.Rules;
using Godot;

namespace GemberMarket.Presentation.World;

/// <summary>What a built neighbourhood leaves for the traffic that drives through it (Traffic/).</summary>
/// <param name="Root">The node that holds everything generated; it goes when another size is built.</param>
/// <param name="Map">The compiled map.</param>
/// <param name="Selection">The part of it that is built.</param>
/// <param name="Kit">The kit's rules.</param>
/// <param name="Models">The models.</param>
/// <param name="Materials">The materials.</param>
/// <param name="Deliveries">Where stores take their goods in, and the liveries and docks.</param>
/// <param name="Entrances">The stores' entrances, by lot.</param>
/// <param name="BackDoors">The stores' roller doors at the back, by lot.</param>
/// <param name="Backs">The backs of the stores that have one, by lot.</param>
/// <param name="StandIns">The placed models that a playing feed replaces.</param>
/// <param name="StandingModels">Where the placed models stand, for whoever has to go round them.</param>
/// <param name="IsFree">Whether somebody has so many metres of room round a point: off the buildings, the water and what stands on the pavements.</param>
/// <param name="Moving">What moves by itself: trains, ships, mills and barriers. Empty round a town.</param>
internal sealed record BuiltWorld(
    Node3D Root,
    RoadMap Map,
    MapSelection Selection,
    Kit Kit,
    ModelLibrary Models,
    WorldMaterials Materials,
    DeliveryRules Deliveries,
    IReadOnlyDictionary<string, StoreEntrance> Entrances,
    IReadOnlyDictionary<string, RollerDoor> BackDoors,
    IReadOnlyDictionary<string, StoreBackPlan> Backs,
    IReadOnlyList<Node3D> StandIns,
    IReadOnlyList<StandingModel> StandingModels,
    Func<Vector2, float, bool> IsFree,
    MovingScenery Moving);
