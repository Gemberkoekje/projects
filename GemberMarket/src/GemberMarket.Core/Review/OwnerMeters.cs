namespace GemberMarket.Core.Review;

/// <summary>An owner's meters at the day's end.</summary>
/// <param name="Owner">The owner's id.</param>
/// <param name="Name">Their name.</param>
/// <param name="Goodwill">Goodwill, 0 to 100.</param>
/// <param name="GoodwillChange">The change today.</param>
/// <param name="Credibility">Credibility, 0 to 100.</param>
public sealed record OwnerMeters(string Owner, string Name, double Goodwill, double GoodwillChange, double Credibility);
