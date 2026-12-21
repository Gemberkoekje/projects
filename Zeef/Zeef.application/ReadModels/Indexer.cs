namespace Zeef.application.ReadModels;

/// <summary>An indexer as Prowlarr lists it.</summary>
public sealed record Indexer
{
    /// <summary>Prowlarr's id: the key of the trust tiers.</summary>
    public required int Id { get; init; }

    /// <summary>The indexer's name.</summary>
    public required string Name { get; init; }

    /// <summary>Prowlarr's privacy: public, semiPrivate or private.</summary>
    public string Privacy { get; init; } = string.Empty;

    /// <summary>Whether it is switched on in Prowlarr.</summary>
    public bool Enabled { get; init; }
}
