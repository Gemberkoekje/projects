using System.Globalization;

namespace GpuStick.Core.Line;

/// <summary>Times the way the window and the gpu command write them.</summary>
public static class Words
{
    /// <summary>Writes a time of day, such as "14:45".</summary>
    /// <param name="at">The time.</param>
    /// <returns>The text.</returns>
    public static string Clock(DateTimeOffset at) => at.ToLocalTime().ToString("HH:mm", CultureInfo.InvariantCulture);

    /// <summary>Writes a time that can be longer ago, such as "14:45", "yesterday 14:45" or "24 Dec 14:45".</summary>
    /// <param name="at">The time.</param>
    /// <param name="now">The time now.</param>
    /// <returns>The text.</returns>
    public static string Moment(DateTimeOffset at, DateTimeOffset now)
    {
        var (day, today) = (at.ToLocalTime().Date, now.ToLocalTime().Date);
        if (day == today)
        {
            return Clock(at);
        }

        return day == today.AddDays(-1) ? $"yesterday {Clock(at)}" : $"{day.ToString("d MMM", CultureInfo.InvariantCulture)} {Clock(at)}";
    }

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

    /// <summary>Writes what a job takes, such as "40%", "GPU exclusive", "6 GB memory", "40%, 6 GB" or "both exclusive".</summary>
    /// <param name="job">The job.</param>
    /// <returns>The text.</returns>
    public static string Share(Job job)
    {
        var gpu = job.IsGpuExclusive ? "GPU exclusive" : string.Create(CultureInfo.InvariantCulture, $"{job.Share}%");
        return job switch
        {
            { IsGpuExclusive: true, IsMemoryExclusive: true } => "both exclusive",
            { UsesGpu: true, IsMemoryExclusive: true } => $"{gpu}, memory exclusive",
            { IsMemoryExclusive: true } => "memory exclusive",
            { UsesGpu: true, Memory: > 0 } => $"{gpu}, {Memory(job.Memory)}",
            { UsesGpu: true } => gpu,
            _ => $"{Memory(job.Memory)} memory",
        };
    }

    /// <summary>Writes an amount of memory, such as "5 GB" or "2.5 GB".</summary>
    /// <param name="gigabytes">The amount in GB.</param>
    /// <returns>The text.</returns>
    public static string Memory(double gigabytes) => string.Create(CultureInfo.InvariantCulture, $"{gigabytes:0.#} GB");

    /// <summary>
    /// Writes how much memory there is for a job. It rounds down: a job of 7 GB that doesn't fit in 6.97 GB shouldn't read that
    /// 7 GB is free.
    /// </summary>
    /// <param name="gigabytes">The amount in GB.</param>
    /// <returns>The text.</returns>
    public static string Room(double gigabytes) => Memory(Math.Floor(gigabytes * 10) / 10);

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
