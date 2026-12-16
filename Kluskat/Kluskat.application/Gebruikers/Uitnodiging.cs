using System.Buffers.Text;
using System.Security.Cryptography;

namespace Kluskat.application.Gebruikers;

/// <summary>Where an invite stands.</summary>
public enum UitnodigingStatus
{
    /// <summary>No such invite.</summary>
    None = 0,

    /// <summary>Can still be used.</summary>
    Open = 1,

    /// <summary>Someone signed in with it.</summary>
    Gebruikt = 2,

    /// <summary>The inviter took it back.</summary>
    Ingetrokken = 3,

    /// <summary>Its week is over.</summary>
    Verlopen = 4,
}

/// <summary>
/// A link an account sends to someone. A maatjes link makes the two of them maatjes; signing in
/// through the owner's also makes an account (a household of its own), anyone else's only works for
/// an account Kluskat already knows. A housemate link (<see cref="Huisgenoot"/>) asks an existing
/// account to share the inviter's list (DESIGN.md §10). One use, valid for a week, and the inviter can
/// take it back. Shared by all households; the token is the document identity.
/// </summary>
public sealed record Uitnodiging
{
    /// <summary>How long an invite can be used.</summary>
    public static TimeSpan Geldigheid { get; } = TimeSpan.FromDays(7);

    /// <summary>The token in the link: 128 random bits, URL-safe base64.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>The account that made it.</summary>
    public Guid Van { get; init; }

    /// <summary>Whether it asks to share the inviter's list, rather than to become maatjes.</summary>
    public bool Huisgenoot { get; init; }

    /// <summary>When it was made (UTC).</summary>
    public DateTime AangemaaktOp { get; init; }

    /// <summary>When it stops working (UTC).</summary>
    public DateTime VerlooptOp { get; init; }

    /// <summary>When the inviter took it back (UTC); <see cref="DateTime.MinValue"/> when not.</summary>
    public DateTime IngetrokkenOp { get; init; }

    /// <summary>The account that used it; <see cref="Guid.Empty"/> while unused.</summary>
    public Guid GebruiktDoor { get; init; }

    /// <summary>When it was used (UTC); <see cref="DateTime.MinValue"/> while unused.</summary>
    public DateTime GebruiktOp { get; init; }

    /// <summary>Where the invite stands at a moment.</summary>
    /// <param name="nu">The moment (UTC).</param>
    /// <returns>Used, withdrawn and expired win over open, in that order.</returns>
    public UitnodigingStatus Status(DateTime nu)
    {
        if (GebruiktDoor != Guid.Empty)
        {
            return UitnodigingStatus.Gebruikt;
        }

        if (IngetrokkenOp != DateTime.MinValue)
        {
            return UitnodigingStatus.Ingetrokken;
        }

        return nu >= VerlooptOp ? UitnodigingStatus.Verlopen : UitnodigingStatus.Open;
    }

    /// <summary>A fresh invite.</summary>
    /// <param name="van">The inviter.</param>
    /// <param name="nu">The moment (UTC).</param>
    /// <returns>An open invite with a new random token.</returns>
    public static Uitnodiging Nieuw(GebruikerId van, DateTime nu) => Nieuw(van, nu, huisgenoot: false);

    /// <summary>A fresh invite of either kind.</summary>
    /// <param name="van">The inviter.</param>
    /// <param name="nu">The moment (UTC).</param>
    /// <param name="huisgenoot">Whether it asks to share the inviter's list.</param>
    /// <returns>An open invite with a new random token.</returns>
    public static Uitnodiging Nieuw(GebruikerId van, DateTime nu, bool huisgenoot) => new Uitnodiging
    {
        Id = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(16)),
        Van = (Guid)(Uuid)van,
        Huisgenoot = huisgenoot,
        AangemaaktOp = nu,
        VerlooptOp = nu + Geldigheid,
    };
}
