using GemberMarket.Core.Events;

namespace GemberMarket.Core.Review;

/// <summary>One line of the day's income or costs.</summary>
/// <param name="Kind">Which line.</param>
/// <param name="Amount">Euros, positive.</param>
public sealed record MoneyLine(MoneyKind Kind, decimal Amount);
