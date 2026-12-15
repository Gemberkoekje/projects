namespace Klaverjas.application.ReadModels;

/// <summary>The Christmas cards for the members, one per member in the season standings (D20).</summary>
public sealed record Kerstkaarten
{
    /// <summary>The season on the cards.</summary>
    public int Jaar { get; init; }

    /// <summary>The club's name, under "Klaverjasclub" on both sides.</summary>
    public string Club { get; init; } = string.Empty;

    /// <summary>The evening the standings go up to; <see cref="DateOnly.MinValue"/> when none is entered.</summary>
    public DateOnly LaatsteAvond { get; init; } = DateOnly.MinValue;

    /// <summary>The next year's first club evening, filled in as the next card evening (Dad can change it).</summary>
    public DateOnly VolgendeAvond { get; init; }

    /// <summary>The cards, in order of place on points.</summary>
    public IReadOnlyList<Kerstkaart> Lijst { get; init; } = [];

    /// <summary>Whether there is no card to print.</summary>
    public bool IsLeeg => Lijst.Count == 0;
}

/// <summary>One member's card: the place on points and on pits, with both totals.</summary>
public sealed record Kerstkaart
{
    /// <summary>The full name.</summary>
    public string Naam { get; init; } = string.Empty;

    /// <summary>The place on points; ties share a place (R5).</summary>
    public int Plaats { get; init; }

    /// <summary>The season's points.</summary>
    public int Punten { get; init; }

    /// <summary>The place on pits, with the same tie rule (R7).</summary>
    public int PlaatsPitten { get; init; }

    /// <summary>The season's pits.</summary>
    public int Pitten { get; init; }
}
