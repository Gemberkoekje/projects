using GemberMarket.Presentation.World.Buildings;
using GemberMarket.Presentation.World.Props;
using GemberMarket.Presentation.World.Rules;
using GemberMarket.Presentation.World.Streets;

namespace GemberMarket.Presentation.World;

/// <summary>What the neighbourhood was built from and what it found, for the living street (W3) to build on.</summary>
/// <param name="Kit">The kit's rules.</param>
/// <param name="Selection">The part of the map built.</param>
/// <param name="Models">The models, loaded once.</param>
/// <param name="Bridges">The bridges built.</param>
/// <param name="StoreDoors">The store fronts' doors.</param>
internal sealed record WorldParts(Kit Kit, MapSelection Selection, ModelLibrary Models, IReadOnlyList<BridgeSpan> Bridges, IReadOnlyList<StoreDoor> StoreDoors);
