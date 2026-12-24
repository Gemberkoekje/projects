namespace Klaverjas.application.Queries;

/// <summary>What removing an evening would change, for the question before it happens (D21).</summary>
public sealed record AvondWeghalenOphalen : IQuery<AvondWeghalenVraag>
{
    /// <summary>The evening.</summary>
    public DateOnly Datum { get; init; }
}
