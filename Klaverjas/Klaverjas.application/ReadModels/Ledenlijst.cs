namespace Klaverjas.application.ReadModels;

/// <summary>The member list for the players, for Dad's print and for his switch (D22).</summary>
public sealed record Ledenlijst
{
    /// <summary>Whether the players can see it.</summary>
    public bool Aan { get; init; }

    /// <summary>The club's name.</summary>
    public string Club { get; init; } = string.Empty;

    /// <summary>Dad's text above the list; may be empty.</summary>
    public string Tekst { get; init; } = string.Empty;

    /// <summary>The day the list last changed; <see cref="DateOnly.MinValue"/> when that isn't known.</summary>
    public DateOnly Bijgewerkt { get; init; } = DateOnly.MinValue;

    /// <summary>The members who take part, by surname.</summary>
    public IReadOnlyList<LedenlijstRegel> Leden { get; init; } = [];

    /// <summary>The members with something still empty, for Dad.</summary>
    /// <returns>Their lines, by surname.</returns>
    public IReadOnlyList<LedenlijstRegel> Onvolledig() => [.. Leden.Where(l => l.Ontbreekt().Count > 0)];
}

/// <summary>One member on the list: what the other members may see.</summary>
public sealed record LedenlijstRegel
{
    /// <summary>First name and surname.</summary>
    public string Naam { get; init; } = string.Empty;

    /// <summary>What the member does for the club; empty for most.</summary>
    public string Functie { get; init; } = string.Empty;

    /// <summary>Mobile number.</summary>
    public string Mobiel { get; init; } = string.Empty;

    /// <summary>Landline number.</summary>
    public string Telefoon { get; init; } = string.Empty;

    /// <summary>Email address.</summary>
    public string Email { get; init; } = string.Empty;

    /// <summary>Postal address.</summary>
    public string Adres { get; init; } = string.Empty;

    /// <summary>Birthday as Dad writes it.</summary>
    public string Verjaardag { get; init; } = string.Empty;

    /// <summary>What Dad hasn't filled in. One phone number is enough, and a function isn't needed.</summary>
    /// <returns>The missing details, in Dutch; empty when the line is complete.</returns>
    public IReadOnlyList<string> Ontbreekt()
    {
        var ontbreekt = new List<string>();
        Nagaan(Mobiel + Telefoon, "telefoon");
        Nagaan(Email, "e-mail");
        Nagaan(Adres, "adres");
        Nagaan(Verjaardag, "verjaardag");
        return ontbreekt;

        void Nagaan(string waarde, string wat)
        {
            if (waarde.Length == 0)
            {
                ontbreekt.Add(wat);
            }
        }
    }

    /// <summary>A player's line on the list.</summary>
    /// <param name="speler">The player.</param>
    /// <returns>The details the members may see, and nothing else.</returns>
    public static LedenlijstRegel Van(Speler speler)
    {
        ArgumentNullException.ThrowIfNull(speler);

        return new LedenlijstRegel
        {
            Naam = speler.Naam,
            Functie = speler.Functie,
            Mobiel = speler.Mobiel,
            Telefoon = speler.Telefoon,
            Email = speler.Email,
            Adres = speler.Adres,
            Verjaardag = speler.Verjaardag,
        };
    }
}
