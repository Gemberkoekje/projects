using GemberMarket.Core.Content;
using GemberMarket.Presentation.World.Geometry;

namespace GemberMarket.Presentation.World;

/// <summary>A segment the world builds.</summary>
/// <param name="Index">Its index in the road map.</param>
/// <param name="Record">Its content record.</param>
/// <param name="Line">Its centre line on the map.</param>
/// <param name="From">The index of its start node.</param>
/// <param name="To">The index of its end node.</param>
internal sealed record SelectedSegment(int Index, MapSegment Record, Polyline Line, int From, int To);
