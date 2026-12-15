namespace GemberMarket.Core.Commands;

/// <summary>Checks today's whole plan and, if it passes, starts the clock. Rejected with every reason at once.</summary>
public sealed record StartDay : GameCommand
{
}
