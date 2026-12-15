using GemberMarket.Core.Goods;

namespace GemberMarket.Core.Projections;

/// <summary>A vehicle of the fleet.</summary>
/// <param name="Id">The vehicle's id.</param>
/// <param name="Name">The vehicle's name.</param>
/// <param name="Type">The vehicle type's id.</param>
/// <param name="Cages">The roll cages it carries.</param>
/// <param name="Temperature">The goods it can carry.</param>
public sealed record VehicleView(string Id, string Name, string Type, int Cages, TemperatureClass Temperature);
