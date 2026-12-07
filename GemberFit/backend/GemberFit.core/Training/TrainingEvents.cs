namespace GemberFit.core.Training;

/// <summary>What the phone sends about training (PLAN.md D43): session logs and "Ik voel me weer goed".</summary>
public sealed record TrainingEvents
{
    /// <summary>No events.</summary>
    public static readonly TrainingEvents None = new TrainingEvents();

    /// <summary>Session logs.</summary>
    public IReadOnlyList<SessionLog> Sessions { get; init; } = [];

    /// <summary>"Ik voel me weer goed" events.</summary>
    public IReadOnlyList<FeelFine> FeelFines { get; init; } = [];
}
