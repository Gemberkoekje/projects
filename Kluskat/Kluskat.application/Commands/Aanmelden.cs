namespace Kluskat.application.Commands;

/// <summary>
/// Someone came back from Google or Microsoft: find the account that sign-in opens. Returns the
/// <see cref="Gebruiker"/>, so it is not an <see cref="ICommand"/>.
/// </summary>
public sealed record Aanmelden
{
    /// <summary>The sign-in, as <c>provider:subject</c>.</summary>
    public string Login { get; init; } = string.Empty;

    /// <summary>The e-mail address the provider gave.</summary>
    public string Email { get; init; } = string.Empty;

    /// <summary>The first name the provider gave.</summary>
    public string Naam { get; init; } = string.Empty;

    /// <summary>
    /// Whether the provider vouches for <see cref="Email"/>: a Google address Google has verified.
    /// Only then may a first sign-in claim the owner's account by its address. A Microsoft account
    /// can carry any address, so it never may.
    /// </summary>
    public bool AdresBetrouwbaar { get; init; }

    /// <summary>
    /// The token of the invite the sign-in came through, if any. It lets a sign-in without an
    /// account make one, and makes an existing account a maatje of the inviter.
    /// </summary>
    public string Uitnodiging { get; init; } = string.Empty;
}
