namespace Kluskat.application.ReadModels;

/// <summary>The maatjes card on the profile: who your maatjes are, and the owner's open invite.</summary>
public sealed record Maatjesoverzicht
{
    /// <summary>Whether this account may invite: only the owner.</summary>
    public bool MagUitnodigen { get; init; }

    /// <summary>The owner's open invite; one with an empty <see cref="Uitnodiging.Id"/> when there is none.</summary>
    public Uitnodiging OpenUitnodiging { get; init; } = new Uitnodiging();

    /// <summary>Whether there is an open invite to show.</summary>
    public bool HeeftOpenUitnodiging => !string.IsNullOrEmpty(OpenUitnodiging.Id);

    /// <summary>The maatjes, longest first.</summary>
    public IReadOnlyList<Maatje> Maatjes { get; init; } = [];
}

/// <summary>One maatje, as the profile shows it: never anything from their list.</summary>
public sealed record Maatje
{
    /// <summary>Their name.</summary>
    public string Naam { get; init; } = string.Empty;

    /// <summary>Their animal.</summary>
    public Dier Dier { get; init; }

    /// <summary>Its coat.</summary>
    public Vacht Vacht { get; init; }

    /// <summary>Maatjes since (UTC).</summary>
    public DateTime Sinds { get; init; }
}
