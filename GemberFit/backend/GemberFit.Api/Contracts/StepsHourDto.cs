namespace GemberFit.Api.Contracts;

/// <summary>One hour of steps: its start (a whole hour) and the steps of each of its 60 minutes.</summary>
public sealed record StepsHourDto
{
    /// <summary>The hour's start.</summary>
    public DateTimeOffset Start { get; init; }

    /// <summary>60 step counts, one per minute.</summary>
    public IReadOnlyList<int> Minutes { get; init; } = [];
}
