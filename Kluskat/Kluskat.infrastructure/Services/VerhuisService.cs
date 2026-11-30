using JasperFx;
using Kluskat.infrastructure.MartenDb;
using Marten;
using System.Diagnostics.CodeAnalysis;

namespace Kluskat.infrastructure.Services;

/// <summary>
/// Gives everything from the time of one user to the owner. Before households existed every row sat in
/// Marten's default tenant; this moves the household documents, the streams and the events from there
/// to the owner's tenant, in one transaction. Runs at every start, after the schema is up to date, and
/// does nothing once the default tenant is empty.
/// </summary>
/// <remarks>
/// Only the <c>tenant_id</c> values change: no event, document or table is rewritten (see
/// <see cref="MartenOpties"/> for why the event store keeps its schema). Shared documents, such as the
/// accounts and the data-protection keys, have no tenant and are left alone.
/// </remarks>
public sealed class VerhuisService(IDocumentStore store, ILogger<VerhuisService> logger)
{
    private readonly IDocumentStore store = store ?? throw new ArgumentNullException(nameof(store));
    private readonly ILogger<VerhuisService> logger = logger ?? throw new ArgumentNullException(nameof(logger));

    /// <summary>Moves whatever is in the default tenant to the owner.</summary>
    /// <param name="eigenaar">The owner's account.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The number of rows moved per table; empty when there was nothing to move.</returns>
    public Task<IReadOnlyDictionary<string, int>> VerhuizenAsync(GebruikerId eigenaar, CancellationToken cancellationToken = default)
    {
        if (eigenaar == GebruikerId.Empty)
        {
            throw new ArgumentException("The owner's account is needed.", nameof(eigenaar));
        }

        return VerplaatsenAsync(HuishoudenSessies.TenantVan(eigenaar), eigenaar, cancellationToken);
    }

    /// <summary>The tables with household rows: the household documents, then the streams and their events.</summary>
    private IReadOnlyList<string> Tabellen()
    {
        var schema = store.Options.Events.DatabaseSchemaName;
        return
        [
            .. MartenOpties.HuishoudenDocumenten.Select(t => store.Options.FindOrResolveDocumentType(t).TableName.QualifiedName),
            $"{schema}.mt_streams",
            $"{schema}.mt_events",
        ];
    }

    [SuppressMessage("Security", "S2077:Formatting SQL queries is security-sensitive", Justification = "The table names come from Marten's own mapping, never from input; the tenant ids are parameters.")]
    [SuppressMessage("Security", "CA2100:Review SQL queries for security vulnerabilities", Justification = "The table names come from Marten's own mapping, never from input; the tenant ids are parameters.")]
    private async Task<IReadOnlyDictionary<string, int>> VerplaatsenAsync(string naar, GebruikerId eigenaar, CancellationToken cancellationToken)
    {
        var verhuisd = new Dictionary<string, int>();

        await using var connection = store.Storage.Database.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        foreach (var tabel in Tabellen())
        {
            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = $"UPDATE {tabel} SET tenant_id = @naar WHERE tenant_id = @van";
            command.Parameters.AddWithValue("naar", naar);
            command.Parameters.AddWithValue("van", StorageConstants.DefaultTenantId);

            var rijen = await command.ExecuteNonQueryAsync(cancellationToken);
            if (rijen > 0)
            {
                verhuisd[tabel] = rijen;
            }
        }

        await transaction.CommitAsync(cancellationToken);

        if (verhuisd.Count > 0)
        {
            logger.LogInformation(
                "Gegevens van voor de huishoudens verhuisd naar de eigenaar {GebruikerId}: {Rijen}",
                (Guid)(Uuid)eigenaar,
                string.Join(", ", verhuisd.Select(v => $"{v.Key} {v.Value}")));
        }

        return verhuisd;
    }
}
