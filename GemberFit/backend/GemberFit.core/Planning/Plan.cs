using System.Text.Json;

namespace GemberFit.core.Planning;

/// <summary>
/// Today's plan (PLAN.md D40): one per local day, made again after every model run and after events
/// until the day's first session is logged. Like the model's rows it holds no time of its own, so
/// making it twice over the same data gives the same plan, and the version only goes up on a change.
/// </summary>
public sealed record Plan
{
    /// <summary>No plan yet.</summary>
    public static readonly Plan None = new Plan();

    /// <summary>The date as text, <c>yyyy-MM-dd</c>: the document's id.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>The local day.</summary>
    public DateOnly Date { get; init; }

    /// <summary>Starts at 1 and goes up whenever the plan changes; a session log names it (D43).</summary>
    public int Version { get; init; }

    /// <summary>Indoor, outdoor or rest.</summary>
    public PlanKind Kind { get; init; }

    /// <summary>Today's readiness, 0–100 (D37), capped after an unwell stop (D41).</summary>
    public int Readiness { get; init; }

    /// <summary>The Dutch headline, a fixed text per band until slice 6.</summary>
    public string Headline { get; init; } = string.Empty;

    /// <summary>At most four reasons, most important first.</summary>
    public IReadOnlyList<PlanReason> Reasons { get; init; } = [];

    /// <summary>The minutes of today's kind before the session was laid out; 0 on a rest day.</summary>
    public int TargetMinutes { get; init; }

    /// <summary>
    /// The indoor session: the proposal on an indoor day, "Of binnen" on an outdoor one (D57);
    /// <see cref="PlannedSession.None"/> on a rest day or when the indoor week cap is used up.
    /// </summary>
    public PlannedSession Session { get; init; } = PlannedSession.None;

    /// <summary>
    /// "Lichter maken", which a rest day's "Toch 10 minuten rustig bewegen" plays too (D38);
    /// <see cref="PlannedSession.None"/> after an unwell stop (D41).
    /// </summary>
    public PlannedSession Lighter { get; init; } = PlannedSession.None;

    /// <summary>
    /// The walk: the proposal on an outdoor day, "Of naar buiten" on an indoor one (D53, D57);
    /// <see cref="PlannedWalk.None"/> on a rest day or when the walks' week cap is used up.
    /// </summary>
    public PlannedWalk Walk { get; init; } = PlannedWalk.None;

    /// <summary>"Lichter maken" outdoors: 10 minutes of easy walking, whenever there is a walk (D53).</summary>
    public PlannedWalk LighterWalk { get; init; } = PlannedWalk.None;

    /// <summary>Today's weather between 08:00 and 20:00, such as "Droog de hele dag · 6°C"; empty without a forecast (D57).</summary>
    public string Weather { get; init; } = string.Empty;

    /// <summary>The week on Vandaag (D58).</summary>
    public PlanWeek Week { get; init; } = PlanWeek.None;

    /// <summary>True from an unwell stop until "Ik voel me weer goed" (D41).</summary>
    public bool Unwell { get; init; }

    /// <summary>True once a session was played today; the plan then stays as it was (D40).</summary>
    public bool Done { get; init; }

    /// <summary>The version of the planner that made it (<see cref="Planner.Version"/>).</summary>
    public int PlannerVersion { get; init; }

    /// <summary>The id of a day's plan.</summary>
    /// <param name="date">The date.</param>
    /// <returns>For example <c>2026-12-07</c>.</returns>
    public static string IdFor(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>Compares everything but the version.</summary>
    /// <param name="other">Another plan.</param>
    /// <returns>True when the phone would show the same.</returns>
    public bool SameContentAs(Plan other)
    {
        ArgumentNullException.ThrowIfNull(other);

        return JsonSerializer.Serialize(this with { Version = 0 }) == JsonSerializer.Serialize(other with { Version = 0 });
    }
}
