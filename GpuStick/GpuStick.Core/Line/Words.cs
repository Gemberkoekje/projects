using System.Globalization;

namespace GpuStick.Core.Line;

/// <summary>Times the way the window and the gpu command write them.</summary>
public static class Words
{
    /// <summary>Writes a time of day, such as "14:45".</summary>
    /// <param name="at">The time.</param>
    /// <returns>The text.</returns>
    public static string Clock(DateTimeOffset at) => at.ToLocalTime().ToString("HH:mm", CultureInfo.InvariantCulture);

    /// <summary>Writes a duration, such as "20 min" or "1 h 30 min". Rounds up, so it is never "0 min".</summary>
    /// <param name="time">The duration.</param>
    /// <returns>The text.</returns>
    public static string Span(TimeSpan time)
    {
        var minutes = Math.Max(1, (int)Math.Ceiling(time.TotalMinutes));
        var (hours, rest) = (minutes / 60, minutes % 60);
        if (hours == 0)
        {
            return $"{minutes} min";
        }

        return rest == 0 ? $"{hours} h" : $"{hours} h {rest} min";
    }

    /// <summary>Writes how much of the GPU a job takes, such as "40%" or "exclusive".</summary>
    /// <param name="job">The job.</param>
    /// <returns>The text.</returns>
    public static string Share(Job job) => job.IsExclusive ? "exclusive" : string.Create(CultureInfo.InvariantCulture, $"{job.Share}%");

    /// <summary>Writes how far a running job is, such as "25 min left" or "10 min over".</summary>
    /// <param name="job">The job.</param>
    /// <param name="now">The time.</param>
    /// <returns>The text.</returns>
    public static string Left(Job job, DateTimeOffset now)
    {
        var left = job.StartedAt + job.Estimate - now;
        return left > TimeSpan.Zero ? $"{Span(left)} left" : $"{Span(-left)} over";
    }
}
