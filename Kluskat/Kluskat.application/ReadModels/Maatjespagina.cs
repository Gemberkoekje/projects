namespace Kluskat.application.ReadModels;

/// <summary>The maatje page: a card per maatje with what they did lately.</summary>
public sealed record Maatjespagina
{
    /// <summary>The maatjes, longest first.</summary>
    public IReadOnlyList<MaatjeKaart> Maatjes { get; init; } = [];
}

/// <summary>One maatje's card: who, how far, and the last week's done klussen. Never what is left.</summary>
public sealed record MaatjeKaart
{
    /// <summary>The maatje's account.</summary>
    public Guid Id { get; init; }

    /// <summary>Their name.</summary>
    public string Naam { get; init; } = string.Empty;

    /// <summary>Their animal.</summary>
    public Dier Dier { get; init; }

    /// <summary>Its coat.</summary>
    public Vacht Vacht { get; init; }

    /// <summary>How grown-up their animal is.</summary>
    public KatVorm Vorm { get; init; }

    /// <summary>What it wears.</summary>
    public Accessoire Accessoire { get; init; }

    /// <summary>Their level.</summary>
    public int Level { get; init; } = 1;

    /// <summary>How many klussen they did this week.</summary>
    public int DezeWeek { get; init; }

    /// <summary>What they did in the last week, newest first.</summary>
    public IReadOnlyList<GedaanKlus> Gedaan { get; init; } = [];
}

/// <summary>One done klus on a maatje's card.</summary>
public sealed record GedaanKlus
{
    /// <summary>The completion, to cheer for.</summary>
    public Guid VoltooiingId { get; init; }

    /// <summary>What was done.</summary>
    public string Naam { get; init; } = string.Empty;

    /// <summary>Where.</summary>
    public string Ruimte { get; init; } = string.Empty;

    /// <summary>When (UTC).</summary>
    public DateTime Op { get; init; }

    /// <summary>The sticker the current account gave it; <see cref="Sticker.None"/> when none yet.</summary>
    public Sticker MijnSticker { get; init; }
}
