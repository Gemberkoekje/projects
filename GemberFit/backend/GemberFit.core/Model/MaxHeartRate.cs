namespace GemberFit.core.Model;

/// <summary>
/// The maximum heart rate in use (PLAN.md D29, D30): entered, else estimated from the age, else the
/// default; raised to the highest clean heart rate held for
/// <see cref="ModelSettings.MaxHeartRateHoldMinutes"/> minutes in a row when that is higher.
/// </summary>
public sealed record MaxHeartRate
{
    /// <summary>Beats per minute.</summary>
    public int Value { get; init; }

    /// <summary>Where <see cref="Value"/> comes from.</summary>
    public MaxHeartRateSource Source { get; init; }

    /// <summary>The estimate from an age, rounded as the app rounds it.</summary>
    /// <param name="age">The age in years.</param>
    /// <returns>208 − 0.7 × age.</returns>
    public static int Estimate(int age) => (int)Math.Round(208 - (0.7 * age), MidpointRounding.AwayFromZero);

    /// <summary>The maximum heart rate in use.</summary>
    /// <param name="profile">What the user entered.</param>
    /// <param name="measured">The highest clean heart rate held long enough; 0 when none.</param>
    /// <param name="settings">The default.</param>
    /// <returns>The value and its source.</returns>
    public static MaxHeartRate For(Profile profile, int measured, ModelSettings settings)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(settings);

        MaxHeartRate configured;
        if (profile.MaxHeartRateOverride > 0)
        {
            configured = new MaxHeartRate { Value = profile.MaxHeartRateOverride, Source = MaxHeartRateSource.Entered };
        }
        else if (profile.Age > 0)
        {
            configured = new MaxHeartRate { Value = Estimate(profile.Age), Source = MaxHeartRateSource.Estimated };
        }
        else
        {
            configured = new MaxHeartRate { Value = settings.DefaultMaxHeartRate, Source = MaxHeartRateSource.Default };
        }

        return measured > configured.Value
            ? new MaxHeartRate { Value = measured, Source = MaxHeartRateSource.Measured }
            : configured;
    }

    /// <summary>
    /// The highest heart rate held for <see cref="ModelSettings.MaxHeartRateHoldMinutes"/> measured
    /// minutes in a row, leaving out step-lock minutes: the lowest minute of the best run, rounded down.
    /// </summary>
    /// <param name="heartRate">Heart rate per minute.</param>
    /// <param name="stepLock">The step-lock minutes.</param>
    /// <param name="settings">The hold.</param>
    /// <returns>The beats per minute; 0 when no run is long enough.</returns>
    public static int Measured(HeartRateSeries heartRate, IReadOnlySet<DateTimeOffset> stepLock, ModelSettings settings)
    {
        ArgumentNullException.ThrowIfNull(heartRate);
        ArgumentNullException.ThrowIfNull(stepLock);
        ArgumentNullException.ThrowIfNull(settings);

        var hold = Math.Max(1, settings.MaxHeartRateHoldMinutes);
        var minutes = heartRate.MeasuredMinutes.Where(minute => !stepLock.Contains(minute)).ToArray();
        var highest = 0.0;
        for (var last = hold - 1; last < minutes.Length; last++)
        {
            var first = last - hold + 1;
            if (minutes[last] - minutes[first] != TimeSpan.FromMinutes(hold - 1))
            {
                continue;
            }

            var held = double.MaxValue;
            for (var index = first; index <= last; index++)
            {
                heartRate.TryGet(minutes[index], out var bpm);
                held = Math.Min(held, bpm);
            }

            highest = Math.Max(highest, held);
        }

        return (int)Math.Floor(highest);
    }
}
