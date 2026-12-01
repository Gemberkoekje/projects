namespace Kluskat.application.Commands;

/// <summary>
/// An account asks for an invite link, on the profile page: a maatjes link, or a housemate link to
/// share its list. Returns the invite, so it is not an <see cref="ICommand"/>.
/// </summary>
public sealed record UitnodigingMaken
{
    /// <summary>Whether the link asks to share this account's list (DESIGN.md §10).</summary>
    public bool Huisgenoot { get; init; }
}
