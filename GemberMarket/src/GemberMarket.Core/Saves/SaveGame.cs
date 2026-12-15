namespace GemberMarket.Core.Saves;

/// <summary>
/// A saved game (BUILD_BRIEF §5.6): the format version, the scenario, the seed and the timestamped command log. Loading
/// replays the commands headless; presentation settings are kept beside it, not in it.
/// </summary>
public sealed record SaveGame
{
    public required int FormatVersion { get; init; }

    public required string Scenario { get; init; }

    public required ulong Seed { get; init; }

    /// <summary>Game seconds the save was made at.</summary>
    public required int Time { get; init; }

    /// <summary>How many happenings had run when the save was made.</summary>
    public required long Step { get; init; }

    public required IReadOnlyList<LoggedCommand> Commands { get; init; }
}
