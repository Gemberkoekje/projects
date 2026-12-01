using System.Text.Json.Serialization;

namespace Kluskat.application.Gebruikers;

/// <summary>
/// An account, and with it a household of its own: its own klussen, completions, skips and cat.
/// Stored as a document shared by all households; everything else lives in the household itself.
/// </summary>
public sealed record Gebruiker
{
    /// <summary>The <see cref="GebruikerId"/> as a plain Guid: the document identity.</summary>
    public Guid Id { get; init; }

    /// <summary>
    /// The sign-ins that open this account, as <c>provider:subject</c> (e.g. <c>google:1084…</c>). A
    /// subject never changes, unlike an e-mail address.
    /// </summary>
    public IReadOnlyList<string> Logins { get; init; } = [];

    /// <summary>
    /// The e-mail address. For the owner this is the configured address that a first Google sign-in
    /// must match; for everyone else it is only what the provider said.
    /// </summary>
    public string Email { get; init; } = string.Empty;

    /// <summary>What Kluskat calls this person; the provider's first name until changed.</summary>
    public string Naam { get; init; } = string.Empty;

    /// <summary>Whether this is the owner: the one account that exists without an invite.</summary>
    public bool IsEigenaar { get; init; }

    /// <summary>When the account was made (UTC).</summary>
    public DateTime AangemaaktOp { get; init; }

    /// <summary>The animal that keeps this household company; <see cref="Dier.None"/> until chosen.</summary>
    public Dier Dier { get; init; }

    /// <summary>The colour of the animal's coat; <see cref="Vacht.None"/> for the animal's default.</summary>
    public Vacht Vacht { get; init; }

    /// <summary>
    /// The account whose klus list this account shares (DESIGN.md §10); <see cref="Guid.Empty"/> for
    /// its own. While it shares, its own list is parked: untouched, back when it stops.
    /// </summary>
    public Guid Huishouden { get; init; }

    /// <summary>Since when it shares <see cref="Huishouden"/> (UTC); <see cref="DateTime.MinValue"/> while it does not.</summary>
    public DateTime HuishoudenSinds { get; init; }

    /// <summary>Whether the account shares a housemate's list instead of using its own.</summary>
    [JsonIgnore]
    public bool DeeltLijstVanAnder => Huishouden != Guid.Empty;

    /// <summary>The account whose klus list this account uses: a housemate's, or its own.</summary>
    [JsonIgnore]
    public GebruikerId Lijst => DeeltLijstVanAnder ? GebruikerId.Create((Uuid)Huishouden) : GebruikerId;

    /// <summary>Whether the account still has to pick its animal and name: an invited account on its first visit.</summary>
    [JsonIgnore]
    public bool MoetKiezen => Dier == Dier.None;

    /// <summary>The typed id.</summary>
    [JsonIgnore]
    public GebruikerId GebruikerId => GebruikerId.Create((Uuid)Id);
}
