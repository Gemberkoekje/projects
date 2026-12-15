namespace GemberMarket.Core.Projections;

/// <summary>One line at the depot.</summary>
/// <param name="Line">The line's id.</param>
/// <param name="Name">The line's name.</param>
/// <param name="Stock">The cases in the depot now.</param>
/// <param name="Planned">The cases planned on today's trips.</param>
/// <param name="CasesPerCage">How many cases fill a roll cage.</param>
/// <param name="LeadDays">Days from ordering to the stock arriving.</param>
public sealed record DepotLineView(string Line, string Name, int Stock, int Planned, int CasesPerCage, int LeadDays);
