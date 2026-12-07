namespace GemberFit.application.Commands;

/// <summary>Store training events from the phone (PLAN.md D43), all of them or none.</summary>
public sealed record SaveEvents
{
    /// <summary>The most events one call takes.</summary>
    public const int MaxEvents = 500;

    /// <summary>Session logs.</summary>
    public IReadOnlyList<SessionLog> Sessions { get; init; } = [];

    /// <summary>"Ik voel me weer goed" events.</summary>
    public IReadOnlyList<FeelFine> FeelFines { get; init; } = [];
}
