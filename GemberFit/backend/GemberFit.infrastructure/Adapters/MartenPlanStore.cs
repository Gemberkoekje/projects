using Marten;

namespace GemberFit.infrastructure.Adapters;

/// <summary>Keeps the plans in Marten, one document per local day.</summary>
public sealed class MartenPlanStore(IDocumentStore store) : IPlanStore
{
    private readonly IDocumentStore store = store ?? throw new ArgumentNullException(nameof(store));

    /// <inheritdoc />
    public async Task<Result<Plan>> GetAsync(DateOnly date, CancellationToken cancellationToken = default)
    {
        await using var session = store.QuerySession();
        var plan = await session.LoadAsync<Plan>(Plan.IdFor(date), cancellationToken);
        return plan is null
            ? Result.WithMessages<Plan>(ValidationMessage.Error($"There is no plan for {Plan.IdFor(date)} yet."))
            : plan;
    }

    /// <inheritdoc />
    public Task<Result> SaveAsync(Plan plan, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(plan);

        return StoreAsync(plan, cancellationToken);
    }

    private async Task<Result> StoreAsync(Plan plan, CancellationToken cancellationToken)
    {
        await using var session = store.LightweightSession();
        session.Store(plan);
        await session.SaveChangesAsync(cancellationToken);
        return Result.OK;
    }
}
