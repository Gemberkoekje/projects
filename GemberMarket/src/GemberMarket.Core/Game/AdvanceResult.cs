namespace GemberMarket.Core.Game;

/// <summary>Where <see cref="GameSession.Advance"/> stopped the clock.</summary>
/// <param name="Time">Game seconds now.</param>
/// <param name="PausedOn">The sequence of the event that paused the clock, or −1 if it ran to the time asked for.</param>
public readonly record struct AdvanceResult(int Time, long PausedOn)
{
    /// <summary>True when an auto-pause event stopped the clock.</summary>
    public bool Paused => PausedOn >= 0;
}
