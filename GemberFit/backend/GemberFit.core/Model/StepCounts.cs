namespace GemberFit.core.Model;

/// <summary>Steps per minute, from the stored hours (PLAN.md D13). A minute that isn't stored has none.</summary>
public sealed class StepCounts
{
    private readonly SortedDictionary<DateTimeOffset, int> steps;

    private StepCounts(SortedDictionary<DateTimeOffset, int> steps) => this.steps = steps;

    /// <summary>The first minute with steps; <see cref="DateTimeOffset.MaxValue"/> when there is none.</summary>
    public DateTimeOffset First => steps.Count == 0 ? DateTimeOffset.MaxValue : steps.Keys.First();

    /// <summary>The minutes with steps, in order.</summary>
    public IEnumerable<KeyValuePair<DateTimeOffset, int>> All => steps;

    /// <summary>Reads the hours.</summary>
    /// <param name="hours">Hours of steps, in any order.</param>
    /// <returns>The steps per minute.</returns>
    public static StepCounts Build(IEnumerable<StepsHour> hours)
    {
        ArgumentNullException.ThrowIfNull(hours);

        var steps = new SortedDictionary<DateTimeOffset, int>();
        foreach (var hour in hours)
        {
            for (var minute = 0; minute < hour.Minutes.Count; minute++)
            {
                if (hour.Minutes[minute] > 0)
                {
                    steps[Minutes.Of(hour.Start).AddMinutes(minute)] = hour.Minutes[minute];
                }
            }
        }

        return new StepCounts(steps);
    }

    /// <summary>The steps of one minute.</summary>
    /// <param name="minute">The minute (see <see cref="Minutes.Of"/>).</param>
    /// <returns>The steps, 0 when none.</returns>
    public int At(DateTimeOffset minute) => steps.TryGetValue(minute, out var count) ? count : 0;
}
