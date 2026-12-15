namespace GemberMarket.Core.Content;

/// <summary>Running costs (BUILD_BRIEF §6.12); prices are per line and day rates per vehicle type.</summary>
public sealed record MoneyBalance
{
    /// <summary>Cost per kilometre by power type.</summary>
    public required IReadOnlyList<PowerCost> PerKm { get; init; }

    /// <summary>Euros per case of depot stock per day.</summary>
    public required decimal HoldingPerCaseDay { get; init; }
}
