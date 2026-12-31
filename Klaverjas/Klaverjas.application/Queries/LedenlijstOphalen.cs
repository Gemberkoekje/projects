namespace Klaverjas.application.Queries;

/// <summary>The member list (D22): for the players only while Dad has it on, for Dad always.</summary>
public sealed record LedenlijstOphalen : IQuery<Ledenlijst>
{
    /// <summary>Whether Dad asks: he sees and prints the list while it is off for the players.</summary>
    public bool VoorBeheer { get; init; }
}
