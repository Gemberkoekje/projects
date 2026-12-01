namespace Kluskat.application.Commands;

/// <summary>The klussen on screen are held for the one looking (DESIGN.md §10.3); an empty list lets go of all.</summary>
public sealed record KlussenVasthouden : ICommand
{
    /// <summary>The klussen on screen, not counting any held for a housemate.</summary>
    public IReadOnlyList<KlusId> Klussen { get; init; } = [];
}
