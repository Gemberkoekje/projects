namespace Kluskat.application.ReadModels;

/// <summary>The "Huisgenoten" card on the profile (DESIGN.md §10): who shares the list, and the open housemate link.</summary>
public sealed record Huisgenotenkaart
{
    /// <summary>The housemates: the one whose list you share, or the one who shares yours.</summary>
    public IReadOnlyList<Huisgenootoverzicht> Huisgenoten { get; init; } = [];

    /// <summary>Whether you share a housemate's list (your own is parked), rather than they yours.</summary>
    public bool DeeltLijstVanAnder { get; init; }

    /// <summary>The open housemate link; one with an empty <see cref="Uitnodiging.Id"/> when there is none.</summary>
    public Uitnodiging OpenUitnodiging { get; init; } = new Uitnodiging();

    /// <summary>Whether there is an open housemate link to show.</summary>
    public bool HeeftOpenUitnodiging => !string.IsNullOrEmpty(OpenUitnodiging.Id);

    /// <summary>Whether a housemate can still be invited: two per household for now.</summary>
    public bool KanUitnodigen => Huisgenoten.Count == 0;
}

/// <summary>One housemate on the card.</summary>
public sealed record Huisgenootoverzicht
{
    /// <summary>Their account.</summary>
    public Guid Id { get; init; }

    /// <summary>Their name.</summary>
    public string Naam { get; init; } = string.Empty;

    /// <summary>Their animal.</summary>
    public Dier Dier { get; init; }

    /// <summary>Its coat.</summary>
    public Vacht Vacht { get; init; }

    /// <summary>Since when the list is shared (UTC).</summary>
    public DateTime Sinds { get; init; }
}
