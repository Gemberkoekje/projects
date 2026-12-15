using GemberMarket.Core.Commands;

namespace GemberMarket.Core.Saves;

/// <summary>An accepted command and the game time it was given at.</summary>
public sealed record LoggedCommand
{
    /// <summary>Game seconds.</summary>
    public required int Time { get; init; }

    /// <summary>How many happenings had run when it was given: where it falls among those of the same second.</summary>
    public required long Step { get; init; }

    public required GameCommand Command { get; init; }
}
