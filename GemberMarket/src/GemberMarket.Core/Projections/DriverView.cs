namespace GemberMarket.Core.Projections;

/// <summary>A driver.</summary>
/// <param name="Id">The driver's id.</param>
/// <param name="Name">The driver's name.</param>
/// <param name="Fatigue">Fatigue now, 0 to 100.</param>
public sealed record DriverView(string Id, string Name, double Fatigue);
