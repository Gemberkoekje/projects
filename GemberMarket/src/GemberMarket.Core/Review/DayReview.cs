namespace GemberMarket.Core.Review;

/// <summary>
/// The review of one day (BUILD_BRIEF §6.12, the S2 part of <c>ReviewView</c>): money, service, every failure with its cause
/// chain, and the owners' and drivers' meters.
/// </summary>
public sealed record DayReview
{
    /// <summary>The game day, from 0.</summary>
    public required int Day { get; init; }

    public required decimal OpeningBalance { get; init; }

    public required decimal ClosingBalance { get; init; }

    public required IReadOnlyList<MoneyLine> Income { get; init; }

    public required IReadOnlyList<MoneyLine> Costs { get; init; }

    public required int SlotsHit { get; init; }

    public required int SlotsMissed { get; init; }

    public required int ShortCases { get; init; }

    public required int SpoiledCases { get; init; }

    public required IReadOnlyList<ShelfLine> Shelves { get; init; }

    public required IReadOnlyList<ReviewFailure> Failures { get; init; }

    public required IReadOnlyList<OwnerMeters> Owners { get; init; }

    public required IReadOnlyList<DriverMeters> Drivers { get; init; }
}
