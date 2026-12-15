namespace GemberMarket.Core.Traffic;

/// <summary>A planned travel time (BUILD_BRIEF §6.3): typical and worst case, in seconds.</summary>
/// <param name="Typical">The typical time: the variation's typical percentile.</param>
/// <param name="Worst">The worst-case time: the variation's worst percentile.</param>
public readonly record struct TravelEstimate(double Typical, double Worst)
{
    /// <summary>The sum of two estimates.</summary>
    /// <param name="a">The first.</param>
    /// <param name="b">The second.</param>
    /// <returns>Their sum.</returns>
    public static TravelEstimate operator +(TravelEstimate a, TravelEstimate b) => new(a.Typical + b.Typical, a.Worst + b.Worst);

    /// <summary>The sum of two estimates.</summary>
    /// <param name="other">The other estimate.</param>
    /// <returns>Their sum.</returns>
    public TravelEstimate Add(TravelEstimate other) => this + other;
}
