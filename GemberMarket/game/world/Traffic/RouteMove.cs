using GemberMarket.Core.Visual;

namespace GemberMarket.Presentation.World.Traffic;

/// <summary>One of a feed vehicle's moves as laid along its path (<see cref="FeedRoute"/>).</summary>
/// <param name="Start">When it starts, in seconds of the day.</param>
/// <param name="End">When it ends.</param>
/// <param name="From">Where it starts, in metres along the path.</param>
/// <param name="To">Where it ends.</param>
/// <param name="Motion">What the vehicle is doing.</param>
/// <param name="DoorsOpen">Whether its rear doors are open.</param>
internal sealed record RouteMove(double Start, double End, double From, double To, VehicleMotion Motion, bool DoorsOpen);
