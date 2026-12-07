namespace GemberFit.core.Planning;

/// <summary>
/// Lays out the rest of the week (PLAN.md D56). Days the walk doesn't fit are strength days. When
/// they hold fewer strength sessions than are still to do, some walkable days become strength days
/// too: of the possible layouts the one with the fewest strength days right after another, and of
/// those the one with the walks earliest, because the forecast is surest early. The other walkable
/// days are walks.
/// </summary>
internal static class WeekLayout
{
    /// <summary>The longest stretch of days laid out: a whole week.</summary>
    public const int MaxDays = 7;

    /// <summary>Lays out the days.</summary>
    /// <param name="walkable">Per day, in order, whether the walk fits it.</param>
    /// <param name="strengthLeft">The strength sessions still to do this week.</param>
    /// <returns>Per day, true for a strength day and false for a walk.</returns>
    public static bool[] Lay(IReadOnlyList<bool> walkable, int strengthLeft)
    {
        ArgumentNullException.ThrowIfNull(walkable);
        if (walkable.Count > MaxDays)
        {
            throw new ArgumentOutOfRangeException(nameof(walkable), walkable.Count, $"A layout covers at most {MaxDays} days.");
        }

        var days = walkable.Count;
        var wet = walkable.Count(fits => !fits);
        var extra = Math.Clamp(strengthLeft - wet, 0, days - wet);

        // Day 0 is the highest bit, so the smaller mask has the walks earlier.
        var best = -1;
        var bestRuns = int.MaxValue;
        for (var mask = 0; mask < 1 << days; mask++)
        {
            if (!Fits(mask, walkable, extra))
            {
                continue;
            }

            var runs = Runs(mask, days);
            if (runs < bestRuns || (runs == bestRuns && mask < best))
            {
                best = mask;
                bestRuns = runs;
            }
        }

        return Enumerable.Range(0, days).Select(day => IsStrength(best, day, days)).ToArray();
    }

    /// <summary>Every unwalkable day is strength, and exactly <paramref name="extra"/> walkable days are.</summary>
    private static bool Fits(int mask, IReadOnlyList<bool> walkable, int extra)
    {
        var days = walkable.Count;
        var chosen = 0;
        for (var day = 0; day < days; day++)
        {
            var strength = IsStrength(mask, day, days);
            if (!walkable[day] && !strength)
            {
                return false;
            }

            chosen += walkable[day] && strength ? 1 : 0;
        }

        return chosen == extra;
    }

    /// <summary>The strength days that come right after another strength day.</summary>
    private static int Runs(int mask, int days)
        => Enumerable.Range(1, Math.Max(0, days - 1)).Count(day => IsStrength(mask, day - 1, days) && IsStrength(mask, day, days));

    private static bool IsStrength(int mask, int day, int days) => (mask & (1 << (days - 1 - day))) != 0;
}
