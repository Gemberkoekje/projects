namespace Kluskat.application.Commands;

/// <summary>Seeds an invited household's starter list, or finishes a seed that stopped halfway.</summary>
public sealed record StarterlijstAanvullen : ICommand
{
    /// <summary>The starter list, in seed order (which decides the stagger within an interval).</summary>
    public IReadOnlyList<Klus.Data> Klussen { get; init; } = [];
}
