namespace GemberMarket.Core.Content;

/// <summary>A store's usual sales of one line on an ordinary Monday, before weekday, time-of-day and events.</summary>
public sealed record LineDemand
{
    /// <summary>The line's id.</summary>
    public required string Line { get; init; }

    /// <summary>Cases sold on an ordinary day.</summary>
    public required double CasesPerDay { get; init; }
}
