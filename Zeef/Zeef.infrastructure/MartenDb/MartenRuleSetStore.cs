using Marten;

namespace Zeef.infrastructure.MartenDb;

/// <summary>The one rule set, as a single document.</summary>
public sealed class MartenRuleSetStore(IDocumentStore store) : IRuleSetStore
{
    private readonly IDocumentStore store = store ?? throw new ArgumentNullException(nameof(store));

    /// <inheritdoc />
    public async Task<RuleSet> LoadAsync(CancellationToken cancellationToken = default)
    {
        await using var session = store.QuerySession();
        var document = await session.LoadAsync<RuleSetDocument>(RuleSetDocument.TheId, cancellationToken);
        return document?.Rules ?? RuleSet.Default;
    }

    /// <inheritdoc />
    public Task SaveAsync(RuleSet rules, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(rules);

        return StoreAsync(rules, cancellationToken);
    }

    private async Task StoreAsync(RuleSet rules, CancellationToken cancellationToken)
    {
        await using var session = store.LightweightSession();
        session.Store(new RuleSetDocument { Rules = rules });
        await session.SaveChangesAsync(cancellationToken);
    }
}

/// <summary>The rule set with the id Marten needs.</summary>
public sealed record RuleSetDocument
{
    /// <summary>There is one rule set.</summary>
    public const string TheId = "regels";

    /// <summary>Always <see cref="TheId"/>.</summary>
    public string Id { get; init; } = TheId;

    /// <summary>The rules.</summary>
    public RuleSet Rules { get; init; } = RuleSet.Default;
}
