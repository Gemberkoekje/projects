namespace GemberFit.application.Commands;

/// <summary>One hour of steps as the phone sends it; <see cref="StepsHour.Create"/> checks it.</summary>
public sealed record StepsHourUpload
{
    /// <summary>The hour's start.</summary>
    public DateTimeOffset Start { get; init; }

    /// <summary>The steps of each of its 60 minutes.</summary>
    public IReadOnlyList<int> Minutes { get; init; } = [];
}
