using Marten;

namespace Kluskat.infrastructure.Adapters.Application;

/// <summary>Keeps the <see cref="Gebruiker"/> documents. They belong to no household, so the sessions are untenanted.</summary>
public sealed class MartenGebruikerStore(IDocumentStore store) : IGebruikerStore
{
    private readonly IDocumentStore store = store ?? throw new ArgumentNullException(nameof(store));

    /// <inheritdoc />
    public async Task<Result<Gebruiker>> MetLoginAsync(string login, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(login))
        {
            return Result.WithMessages<Gebruiker>(ValidationMessage.Error("Geen aanmelding opgegeven."));
        }

        using var session = store.QuerySession();
        var gebruiker = await session.Query<Gebruiker>().Where(g => g.Logins.Contains(login)).FirstOrDefaultAsync(cancellationToken);

        return gebruiker is null
            ? Result.WithMessages<Gebruiker>(ValidationMessage.Error("Geen account met deze aanmelding."))
            : Result.For(gebruiker);
    }

    /// <inheritdoc />
    public async Task<Result<Gebruiker>> LadenAsync(GebruikerId id, CancellationToken cancellationToken = default)
    {
        if (id == GebruikerId.Empty)
        {
            return Result.WithMessages<Gebruiker>(ValidationMessage.Error("Geen account opgegeven."));
        }

        using var session = store.QuerySession();
        var gebruiker = await session.LoadAsync<Gebruiker>((Guid)(Uuid)id, cancellationToken);

        return gebruiker is null
            ? Result.WithMessages<Gebruiker>(ValidationMessage.Error("Dit account bestaat niet (meer)."))
            : Result.For(gebruiker);
    }

    /// <inheritdoc />
    public async Task<Result<Gebruiker>> EigenaarAsync(CancellationToken cancellationToken = default)
    {
        using var session = store.QuerySession();
        var eigenaar = await session.Query<Gebruiker>().Where(g => g.IsEigenaar).FirstOrDefaultAsync(cancellationToken);

        return eigenaar is null
            ? Result.WithMessages<Gebruiker>(ValidationMessage.Error("Er is nog geen eigenaar."))
            : Result.For(eigenaar);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Gebruiker>> AlleAsync(CancellationToken cancellationToken = default)
    {
        using var session = store.QuerySession();
        return await session.Query<Gebruiker>().ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Gebruiker>> OpLijstAsync(GebruikerId lijst, CancellationToken cancellationToken = default)
    {
        var id = (Guid)(Uuid)lijst;

        using var session = store.QuerySession();
        return await session.Query<Gebruiker>().Where(g => g.Huishouden == id).ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public Task OpslaanAsync(Gebruiker gebruiker, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(gebruiker);

        return StoreAsync(gebruiker, cancellationToken);
    }

    private async Task StoreAsync(Gebruiker gebruiker, CancellationToken cancellationToken)
    {
        using var session = store.LightweightSession();
        session.Store(gebruiker);
        await session.SaveChangesAsync(cancellationToken);
    }
}
