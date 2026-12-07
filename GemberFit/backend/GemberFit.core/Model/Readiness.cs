namespace GemberFit.core.Model;

/// <summary>Readiness, 0–100 (the brief's, without the "unwell" cap until slice 5; PLAN.md D29).</summary>
public static class Readiness
{
    /// <summary>Works out a day's readiness.</summary>
    /// <param name="buffer">The day's buffer.</param>
    /// <param name="fatigue">The day's fatigue.</param>
    /// <param name="restingHeartRate">The night's resting heart rate; 0 when unknown.</param>
    /// <param name="restingBaseline">The resting heart rate's baseline.</param>
    /// <param name="sleepMinutes">Minutes asleep that night; 0 when there was no session.</param>
    /// <param name="settings">The numbers.</param>
    /// <returns><c>60 + 80 × form / buffer</c>, clamped, minus the penalties; 60 while the buffer is 0.</returns>
    public static int Of(double buffer, double fatigue, double restingHeartRate, double restingBaseline, int sleepMinutes, ModelSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var readiness = buffer <= 0
            ? settings.ReadinessBase
            : Math.Clamp(settings.ReadinessBase + (settings.ReadinessFormScale * (buffer - fatigue) / buffer), 0, 100);

        if (restingHeartRate > 0)
        {
            var raised = restingHeartRate - restingBaseline;
            if (raised >= settings.RestingHighBpm)
            {
                readiness -= settings.RestingHighPenalty;
            }
            else if (raised >= settings.RestingRaisedBpm)
            {
                readiness -= settings.RestingPenalty;
            }
        }

        // No session at all is missing data, not a short night.
        if (sleepMinutes > 0 && sleepMinutes < settings.ShortSleepHours * 60)
        {
            readiness -= settings.ShortSleepPenalty;
        }

        return (int)Math.Round(Math.Clamp(readiness, 0, 100), MidpointRounding.AwayFromZero);
    }
}
