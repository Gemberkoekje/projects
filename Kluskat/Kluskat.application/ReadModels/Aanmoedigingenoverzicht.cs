namespace Kluskat.application.ReadModels;

/// <summary>The cheer card on the klus screen: the stickers you have not said "Dank je" for.</summary>
public sealed record Aanmoedigingenoverzicht
{
    /// <summary>The new cheers, newest first.</summary>
    public IReadOnlyList<OntvangenAanmoediging> Nieuw { get; init; } = [];
}

/// <summary>One cheer as the card shows it.</summary>
public sealed record OntvangenAanmoediging
{
    /// <summary>Who cheered.</summary>
    public string VanNaam { get; init; } = string.Empty;

    /// <summary>Their animal, which also decides the fourth sticker.</summary>
    public Dier VanDier { get; init; }

    /// <summary>Its coat.</summary>
    public Vacht VanVacht { get; init; }

    /// <summary>How grown-up their animal is.</summary>
    public KatVorm VanVorm { get; init; }

    /// <summary>What it wears.</summary>
    public Accessoire VanAccessoire { get; init; }

    /// <summary>The klus they cheered for.</summary>
    public string KlusNaam { get; init; } = string.Empty;

    /// <summary>The sticker.</summary>
    public Sticker Sticker { get; init; }
}
