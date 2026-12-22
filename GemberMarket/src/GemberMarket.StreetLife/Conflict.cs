namespace GemberMarket.StreetLife;

/// <summary>Another turn of the same junction that crosses or joins a turn.</summary>
/// <param name="Other">The other turn.</param>
/// <param name="ClearAt">How far along the other turn a vehicle's tail must be to be out of the way.</param>
/// <param name="MineTo">How far along this turn a vehicle's tail must be to be out of the other's way.</param>
/// <param name="OtherFirst">Whether traffic on the other turn goes first.</param>
public readonly record struct Conflict(Way Other, float ClearAt, float MineTo, bool OtherFirst);
