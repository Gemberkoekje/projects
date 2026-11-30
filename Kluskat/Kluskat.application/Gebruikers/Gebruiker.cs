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

    /// <summary>The typed id.</summary>
    [JsonIgnore]
    public GebruikerId GebruikerId => GebruikerId.Create((Uuid)Id);
}
