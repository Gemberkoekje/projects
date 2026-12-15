namespace GemberMarket.Core.Game;

/// <summary>What became of a stop.</summary>
internal enum StopState
{
    None = 0,
    Pending,
    Delivered,
    Refused,
}
