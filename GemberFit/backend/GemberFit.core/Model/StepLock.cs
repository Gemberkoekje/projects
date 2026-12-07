namespace GemberFit.core.Model;

/// <summary>
/// The step-lock check (PLAN.md D27, the brief's rule): a band can mistake the step rhythm for the
/// pulse. Minutes with at least <see cref="ModelSettings.StepLockMinSteps"/> steps and a heart rate
/// within <see cref="ModelSettings.StepLockBpm"/> of the steps per minute, for
/// <see cref="ModelSettings.StepLockRunMinutes"/> minutes in a row, are flagged and count half.
/// </summary>
public static class StepLock
{
    /// <summary>Finds the flagged minutes.</summary>
    /// <param name="heartRate">Heart rate per minute.</param>
    /// <param name="steps">Steps per minute.</param>
    /// <param name="settings">The rule's numbers.</param>
    /// <returns>The flagged minutes.</returns>
    public static HashSet<DateTimeOffset> Find(HeartRateSeries heartRate, StepCounts steps, ModelSettings settings)
    {
        ArgumentNullException.ThrowIfNull(heartRate);
        ArgumentNullException.ThrowIfNull(steps);
        ArgumentNullException.ThrowIfNull(settings);

        var flagged = new HashSet<DateTimeOffset>();
        var run = new List<DateTimeOffset>();
        foreach (var (minute, count) in steps.All)
        {
            var locked = count >= settings.StepLockMinSteps
                && heartRate.TryGet(minute, out var bpm)
                && Math.Abs(bpm - count) <= settings.StepLockBpm;

            if (run.Count > 0 && (!locked || run[^1].AddMinutes(1) != minute))
            {
                Close(run, flagged, settings.StepLockRunMinutes);
            }

            if (locked)
            {
                run.Add(minute);
            }
        }

        Close(run, flagged, settings.StepLockRunMinutes);
        return flagged;
    }

    private static void Close(List<DateTimeOffset> run, HashSet<DateTimeOffset> flagged, int length)
    {
        if (run.Count >= length)
        {
            flagged.UnionWith(run);
        }

        run.Clear();
    }
}
