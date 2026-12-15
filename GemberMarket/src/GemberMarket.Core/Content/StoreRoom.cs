namespace GemberMarket.Core.Content;

/// <summary>A store's room per temperature class, in cases: shelves and backroom together.</summary>
public sealed record StoreRoom
{
    /// <summary>Cases of ambient goods it can hold.</summary>
    public required int Ambient { get; init; }

    /// <summary>Cases of chilled goods it can hold.</summary>
    public required int Chilled { get; init; }
}
