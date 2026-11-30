using Qowaiv.Diagnostics.Contracts;

namespace Kluskat.application.Gebruikers;

/// <summary>
/// The household this request (or start-up step) works on. Scoped: the web app chooses it from the
/// sign-in cookie at the start of every request, and the stores open their sessions for it.
/// </summary>
/// <remarks>
/// Nothing above the stores passes a household around: the handlers are the same as when there was
/// one user. A store used before a household is chosen throws instead of reading a default, so a
/// forgotten step fails loudly rather than showing nothing, or worse, someone else's list.
/// </remarks>
[Mutable("Chosen once per scope, after the scope exists.")]
public sealed class HuidigHuishouden
{
    /// <summary>The account whose household this is; empty until chosen.</summary>
    public GebruikerId Gebruiker { get; private set; }

    /// <summary>Whether a household has been chosen.</summary>
    public bool IsGekozen => Gebruiker != GebruikerId.Empty;

    /// <summary>Chooses the household, once per scope.</summary>
    /// <param name="gebruiker">The account.</param>
    /// <exception cref="ArgumentException">The account is empty.</exception>
    /// <exception cref="InvalidOperationException">This scope already works on another household.</exception>
    public void Kiezen(GebruikerId gebruiker)
    {
        if (gebruiker == GebruikerId.Empty)
        {
            throw new ArgumentException("A household needs an account.", nameof(gebruiker));
        }

        if (IsGekozen && Gebruiker != gebruiker)
        {
            throw new InvalidOperationException("This scope already works on another household.");
        }

        Gebruiker = gebruiker;
    }
}
