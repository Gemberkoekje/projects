namespace GemberFit.core.Model;

/// <summary>Where the maximum heart rate in use comes from (PLAN.md D30).</summary>
public enum MaxHeartRateSource
{
    /// <summary>No source: never in use.</summary>
    None = 0,

    /// <summary>Neither an age nor an override is known: <see cref="ModelSettings.DefaultMaxHeartRate"/>.</summary>
    Default = 1,

    /// <summary>Estimated from the age: 208 − 0.7 × age.</summary>
    Estimated = 2,

    /// <summary>Entered in Instellingen.</summary>
    Entered = 3,

    /// <summary>Measured by the band, held for two minutes, and higher than the others.</summary>
    Measured = 4,
}
