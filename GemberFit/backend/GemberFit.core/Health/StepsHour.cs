namespace GemberFit.core.Health;

/// <summary>
/// One hour of steps, per minute, as Health Connect sums them over its app priority (PLAN.md D13).
/// An upload replaces the whole hour, so a minute that is no longer in it drops to zero.
/// </summary>
public sealed record StepsHour
{
    /// <summary>The number of minutes in an hour, and so of <see cref="Minutes"/>.</summary>
    public const int MinutesPerHour = 60;

    /// <summary>The hour's start in UTC, as text (see <see cref="IdFor"/>).</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>The hour's start, in UTC.</summary>
    public DateTimeOffset Start { get; init; }

    /// <summary>The steps of each minute, 60 of them.</summary>
    public IReadOnlyList<int> Minutes { get; init; } = [];

    /// <summary>When the backend received this version of the hour.</summary>
    public DateTimeOffset ReceivedOn { get; init; }

    /// <summary>The id of the hour that starts at <paramref name="start"/>.</summary>
    /// <param name="start">The hour's start, in any zone offset.</param>
    /// <returns>For example <c>2026-12-05T08:00Z</c>.</returns>
    public static string IdFor(DateTimeOffset start)
        => start.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm'Z'", CultureInfo.InvariantCulture);

    /// <summary>Makes an hour of steps, checking its shape.</summary>
    /// <param name="start">The hour's start: a whole hour, in any zone offset.</param>
    /// <param name="minutes">The steps of each of its 60 minutes.</param>
    /// <param name="receivedOn">When the backend received it.</param>
    /// <returns>The hour, or what is wrong with it.</returns>
    public static Result<StepsHour> Create(DateTimeOffset start, IReadOnlyList<int> minutes, DateTimeOffset receivedOn)
    {
        var steps = minutes ?? [];
        var messages = new List<IValidationMessage>();
        var utc = start.ToUniversalTime();
        if (utc.Ticks % TimeSpan.TicksPerHour != 0)
        {
            messages.Add(ValidationMessage.Error($"Steps hour {start:O} does not start on a whole hour.", nameof(Start)));
        }

        if (steps.Count != MinutesPerHour)
        {
            messages.Add(ValidationMessage.Error($"Steps hour {start:O} has {steps.Count} minutes, not {MinutesPerHour}.", nameof(Minutes)));
        }

        if (steps.Any(count => count < 0))
        {
            messages.Add(ValidationMessage.Error($"Steps hour {start:O} has a negative minute.", nameof(Minutes)));
        }

        return messages.Count > 0
            ? Result.WithMessages<StepsHour>(messages)
            : new StepsHour { Id = IdFor(utc), Start = utc, Minutes = steps.ToArray(), ReceivedOn = receivedOn };
    }

    /// <summary>The end of the last minute with steps, or <see cref="Start"/> when the hour has none.</summary>
    /// <returns>A time within the hour.</returns>
    public DateTimeOffset LastStepEnd()
    {
        for (var minute = Minutes.Count - 1; minute >= 0; minute--)
        {
            if (Minutes[minute] > 0)
            {
                return Start.AddMinutes(minute + 1);
            }
        }

        return Start;
    }
}
