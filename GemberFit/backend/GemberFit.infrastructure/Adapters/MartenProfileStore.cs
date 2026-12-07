using GemberFit.infrastructure.MartenDb;
using Marten;

namespace GemberFit.infrastructure.Adapters;

/// <summary>Keeps the one profile in Marten.</summary>
public sealed class MartenProfileStore(IDocumentStore store) : IProfileStore
{
    private readonly IDocumentStore store = store ?? throw new ArgumentNullException(nameof(store));

    /// <inheritdoc />
    public async Task<Profile> GetAsync(CancellationToken cancellationToken = default)
    {
        await using var session = store.QuerySession();
        var document = await session.LoadAsync<ProfileDocument>(ProfileDocument.TheId, cancellationToken);
        return document is null ? Profile.Empty : document.ToProfile();
    }

    /// <inheritdoc />
    public Task<Result> SaveAsync(Profile profile, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(profile);

        return StoreAsync(profile, cancellationToken);
    }

    private async Task<Result> StoreAsync(Profile profile, CancellationToken cancellationToken)
    {
        await using var session = store.LightweightSession();
        session.Store(ProfileDocument.From(profile));
        await session.SaveChangesAsync(cancellationToken);
        return Result.OK;
    }
}
