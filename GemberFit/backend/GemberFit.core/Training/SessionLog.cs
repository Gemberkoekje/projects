using System.Text.Json.Serialization;
using GemberFit.core.Model;

namespace GemberFit.core.Training;

/// <summary>
/// One played session, sent by the phone when it ends (PLAN.md D43). The id is made on the phone,
/// so sending it again overwrites it.
/// </summary>
public sealed record SessionLog
{
    /// <summary>The longest id the backend takes.</summary>
    public const int MaxIdLength = 100;

    /// <summary>The most planned minutes the backend takes; sessions run 10–45 and walks 10–60 (D34, D54).</summary>
    public const int MaxPlannedMinutes = 180;

    /// <summary>The phone's id for this session.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>The date of the plan it was played from.</summary>
    public DateOnly PlanDate { get; init; }

    /// <summary>The version of that plan.</summary>
    public int PlanVersion { get; init; }

    /// <summary>Which of the plan's sessions was played.</summary>
    public SessionVariant Variant { get; init; }

    /// <summary>When the warm-up started.</summary>
    public DateTimeOffset StartedAt { get; init; }

    /// <summary>When the session ended, completed or not.</summary>
    public DateTimeOffset EndedAt { get; init; }

    /// <summary>The minutes the played session was planned at.</summary>
    public int PlannedMinutes { get; init; }

    /// <summary>How it ended.</summary>
    public SessionOutcome Outcome { get; init; }

    /// <summary>Per exercise, the target and the sets played (D45); empty for a walk.</summary>
    public IReadOnlyList<ExerciseLog> Exercises { get; init; } = [];

    /// <summary>A walk's stretches as played (D60); empty for an indoor session.</summary>
    public IReadOnlyList<StretchLog> Stretches { get; init; } = [];

    /// <summary>The second of a walk at which "Verder rustig" was tapped (D53); 0 when it wasn't.</summary>
    public int EasyFromSecond { get; init; }

    /// <summary>The stop, when <see cref="Outcome"/> is <see cref="SessionOutcome.Stopped"/>; otherwise <see cref="SessionStop.None"/>.</summary>
    public SessionStop Stop { get; init; } = SessionStop.None;

    /// <summary>When the backend received it; set by the backend.</summary>
    public DateTimeOffset ReceivedOn { get; init; }

    /// <summary>True when played to the end (D34).</summary>
    [JsonIgnore]
    public bool Completed => Outcome == SessionOutcome.Completed;

    /// <summary>The local day it was played on.</summary>
    /// <param name="zone">The zone of the days.</param>
    /// <returns>The day the warm-up started.</returns>
    public DateOnly Day(TimeZoneInfo zone) => Minutes.DayOf(StartedAt, zone);

    /// <summary>The minutes it counts for in the week (D35).</summary>
    /// <returns>The planned minutes when completed; otherwise the minutes it lasted, at most the planned ones.</returns>
    public int MinutesDone()
        => Completed
            ? PlannedMinutes
            : Math.Min(PlannedMinutes, (int)Math.Round((EndedAt - StartedAt).TotalMinutes, MidpointRounding.AwayFromZero));

    /// <summary>Checks the log as it arrived.</summary>
    /// <returns>OK, or what is wrong.</returns>
    public Result Validate()
    {
        var messages = new List<IValidationMessage>();
        var name = string.IsNullOrWhiteSpace(Id) ? "a session log" : $"session log '{Id}'";
        if (string.IsNullOrWhiteSpace(Id) || Id.Length > MaxIdLength)
        {
            messages.Add(ValidationMessage.Error($"A session log needs an id of 1 to {MaxIdLength} characters.", nameof(Id)));
        }

        if (PlanDate == default || Variant == SessionVariant.None || Outcome == SessionOutcome.None)
        {
            messages.Add(ValidationMessage.Error($"The {name} needs a plan date, a variant and an outcome.", nameof(PlanDate)));
        }

        if (StartedAt == default || EndedAt < StartedAt || EndedAt - StartedAt > TimeSpan.FromDays(1))
        {
            messages.Add(ValidationMessage.Error($"The {name} needs a start, and an end within a day after it.", nameof(StartedAt)));
        }

        if (PlannedMinutes < 0 || PlannedMinutes > MaxPlannedMinutes)
        {
            messages.Add(ValidationMessage.Error($"The {name} has {PlannedMinutes} planned minutes; 0–{MaxPlannedMinutes} are allowed.", nameof(PlannedMinutes)));
        }

        if ((Outcome == SessionOutcome.Stopped) != ((Stop ?? SessionStop.None).Reason != StopReason.None) || (Stop ?? SessionStop.None).AtSecond < 0)
        {
            messages.Add(ValidationMessage.Error($"The {name} has a stop with a reason exactly when it was stopped.", nameof(Stop)));
        }

        if (!(Exercises ?? []).All(IsValid))
        {
            messages.Add(ValidationMessage.Error($"The {name} has an exercise or set without an id, or with a negative number.", nameof(Exercises)));
        }

        if (!(Stretches ?? []).All(stretch => stretch is not null && stretch.Pace != WalkPace.None && stretch.Seconds >= 0 && stretch.Done >= 0) || EasyFromSecond < 0)
        {
            messages.Add(ValidationMessage.Error($"The {name} has a stretch without a pace, or a negative number.", nameof(Stretches)));
        }

        return Result.WithMessages(messages);
    }

    private static bool IsValid(ExerciseLog exercise)
        => exercise is not null
        && !string.IsNullOrWhiteSpace(exercise.ExerciseId)
        && exercise.Target >= 0
        && (exercise.Sets ?? []).All(set => set is not null && !string.IsNullOrWhiteSpace(set.ExerciseId) && set.Target >= 0 && set.Done >= 0);
}
