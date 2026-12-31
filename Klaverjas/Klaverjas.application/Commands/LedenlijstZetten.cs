namespace Klaverjas.application.Commands;

/// <summary>"Ledenlijst aanzetten" and "Ledenlijst uitzetten" (D22): all members at once, or nobody.</summary>
public sealed record LedenlijstZetten : ICommand
{
    /// <summary>Whether the players can see the list from now on.</summary>
    public bool Aan { get; init; }
}
