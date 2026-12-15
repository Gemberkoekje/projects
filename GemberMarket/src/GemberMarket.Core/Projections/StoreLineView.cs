namespace GemberMarket.Core.Projections;

/// <summary>One line in one store today.</summary>
/// <param name="Line">The line's id.</param>
/// <param name="LineName">The line's name.</param>
/// <param name="DueToday">The cases of today's order still to deliver.</param>
/// <param name="DueTomorrow">The cases of tomorrow's order still to deliver.</param>
/// <param name="Stock">The cases in the store, shelf and backroom.</param>
/// <param name="Planned">The cases planned for the store on today's trips.</param>
public sealed record StoreLineView(string Line, string LineName, int DueToday, int DueTomorrow, int Stock, int Planned);
