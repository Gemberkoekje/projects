namespace GemberMarket.Core.Causes;

/// <summary>
/// Why something went wrong (BUILD_BRIEF §5.4): a typed kind, whether a planner could have seen it coming, where and when,
/// how big, and the causes it came from. A failure event names one cause; at most two steps lead from it to the roots
/// (the review's two clicks): an intermediate cause such as <see cref="CauseKind.SlotMissed"/> lists the roots as its
/// <see cref="Parents"/>.
/// </summary>
public sealed record Cause
{
    /// <summary>Its index in the session's cause list.</summary>
    public required int Id { get; init; }

    public required CauseKind Kind { get; init; }

    /// <summary>A finer reason within the kind, such as <c>noStop</c> for <see cref="CauseKind.NotPlanned"/>; empty if none.</summary>
    public string Variant { get; init; } = "";

    /// <summary>Whether a planner could have known it in advance: false only for accidents and surprises.</summary>
    public required bool Foreseeable { get; init; }

    /// <summary>Game seconds.</summary>
    public required int Time { get; init; }

    public string Store { get; init; } = "";

    public string Line { get; init; } = "";

    public string Trip { get; init; } = "";

    public string Vehicle { get; init; } = "";

    public string Driver { get; init; } = "";

    public string Incident { get; init; } = "";

    /// <summary>The segment where it mattered most, or −1.</summary>
    public int Segment { get; init; } = -1;

    /// <summary>The time it cost.</summary>
    public double Seconds { get; init; }

    /// <summary>The goods it concerned.</summary>
    public int Cases { get; init; }

    /// <summary>The ids of the causes this one came from; empty for a root.</summary>
    public IReadOnlyList<int> Parents { get; init; } = [];

    /// <summary>The cause as the review shows it, from <c>content/text/causes.json</c>.</summary>
    public required string Text { get; init; }
}
