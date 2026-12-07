namespace GemberFit.Api.Contracts;

/// <summary>
/// The body of <c>POST /api/events</c>: training events from the phone's queue (PLAN.md D43). The
/// shapes are the core records; <c>receivedOn</c> is set by the backend. See
/// <c>samples/events.json</c>.
/// </summary>
public sealed record EventsRequest
{
    /// <summary>Session logs.</summary>
    public IReadOnlyList<SessionLog> Sessions { get; init; } = [];

    /// <summary>"Ik voel me weer goed" events.</summary>
    public IReadOnlyList<FeelFine> FeelFines { get; init; } = [];

    /// <summary>The command this request asks for.</summary>
    /// <returns>The command.</returns>
    public SaveEvents ToCommand() => new SaveEvents { Sessions = Sessions ?? [], FeelFines = FeelFines ?? [] };
}
