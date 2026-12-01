using Qowaiv.Diagnostics.Contracts;

namespace Kluskat.application.Gebruikers;

/// <summary>
/// The household this request (or start-up step) works on. Scoped: the web app chooses it at the
/// start of every request from the signed-in account, and the stores open their sessions for it.
/// </summary>
/// <remarks>
/// <para>
/// Two ids, since housemates share a list (DESIGN.md §10): <see cref="Gebruiker"/> is the account,
/// whose own documents (completion log, skips, profile) the personal stores read and write;
/// <see cref="Lijst"/> is the account whose klus list this household uses: its own, or the
/// housemate's whose list it shares.
/// </para>
/// <para>
/// Nothing above the stores passes a household around: the handlers are the same as when there was
/// one user. A store used before a household is chosen throws instead of reading a default, so a
/// forgotten step fails loudly rather than showing nothing, or worse, someone else's list.
/// </para>
/// </remarks>
[Mutable("Chosen once per scope, after the scope exists.")]
public sealed class HuidigHuishouden
{
    /// <summary>The signed-in account; empty until chosen.</summary>
    public GebruikerId Gebruiker { get; private set; }

    /// <summary>The account whose klus list is used: <see cref="Gebruiker"/> itself unless it shares a housemate's.</summary>
    public GebruikerId Lijst { get; private set; }

    /// <summary>Whether a household has been chosen.</summary>
    public bool IsGekozen => Gebruiker != GebruikerId.Empty;

    /// <summary>Whether the list is the account's own (not a housemate's).</summary>
    public bool IsEigenLijst => IsGekozen && Lijst == Gebruiker;

    /// <summary>Chooses an account on its own list, once per scope.</summary>
    /// <param name="gebruiker">The account.</param>
    /// <exception cref="ArgumentException">The account is empty.</exception>
    /// <exception cref="InvalidOperationException">This scope already works on another household.</exception>
    public void Kiezen(GebruikerId gebruiker) => Kiezen(gebruiker, gebruiker);

    /// <summary>Chooses an account and the list it uses, once per scope.</summary>
    /// <param name="gebruiker">The account.</param>
    /// <param name="lijst">The account whose list it uses.</param>
    /// <exception cref="ArgumentException">The account or the list is empty.</exception>
    /// <exception cref="InvalidOperationException">This scope already works on another household.</exception>
    public void Kiezen(GebruikerId gebruiker, GebruikerId lijst)
    {
        if (gebruiker == GebruikerId.Empty)
        {
            throw new ArgumentException("A household needs an account.", nameof(gebruiker));
        }

        if (lijst == GebruikerId.Empty)
        {
            throw new ArgumentException("A household needs a list.", nameof(lijst));
        }

        if (IsGekozen && (Gebruiker != gebruiker || Lijst != lijst))
        {
            throw new InvalidOperationException("This scope already works on another household.");
        }

        Gebruiker = gebruiker;
        Lijst = lijst;
    }
}
