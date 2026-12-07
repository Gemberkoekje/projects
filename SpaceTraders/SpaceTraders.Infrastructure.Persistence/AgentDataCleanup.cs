using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using SpaceTraders.Infrastructure.Persistence.Entities;

namespace SpaceTraders.Infrastructure.Persistence;

/// <summary>
/// Keeps the rows of one agent only: the active one. An earlier agent's rows (the agent before a
/// server reset, say) are deleted, except its run summaries in <c>runs</c>.
/// </summary>
public static class AgentDataCleanup
{
    // Deleting a whole agent can take longer than the usual 30 s command timeout. It only happens
    // once per agent; after that each statement finds nothing to delete.
    private static readonly TimeSpan CommandTimeout = TimeSpan.FromMinutes(10);

    /// <summary>The tables whose rows belong to an agent and are deleted with it.</summary>
    public static IReadOnlyList<string> AgentTables(IModel model) =>
        model.GetEntityTypes()
            .Where(entity => entity.ClrType != typeof(Run) && entity.FindProperty(nameof(Run.AgentId)) is not null)
            .Select(entity => entity.GetTableName())
            .OfType<string>()
            .Order(StringComparer.Ordinal)
            .ToList();

    private const double Megabyte = 1024 * 1024;

    /// <summary>
    /// Deletes every other agent's rows, table by table, and gives each table it deleted from its
    /// space back (B99). A table that fails is logged and left for the next start. Needs a
    /// relational database; the in-memory one of unit tests is left alone.
    /// </summary>
    public static async Task DeleteOtherAgentsAsync(SpaceTradersDbContext db, ILogger logger, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(db.AgentId);
        if (!db.Database.IsRelational())
        {
            return;
        }

        var sql = db.GetService<ISqlGenerationHelper>();
        db.Database.SetCommandTimeout(CommandTimeout);
        var compactedTables = 0;
        long bytesBefore = 0;
        long bytesAfter = 0;
        foreach (var table in AgentTables(db.Model))
        {
            var identifier = sql.DelimitIdentifier(table);
            if (await DeleteAsync(db, sql, identifier, table, logger, cancellationToken) == 0)
            {
                continue;
            }

            var compaction = await CompactAsync(db, identifier, table, logger, cancellationToken);
            if (compaction.Done)
            {
                compactedTables++;
                bytesBefore += compaction.BytesBefore;
                bytesAfter += compaction.BytesAfter;
            }
        }

        if (compactedTables > 0)
        {
            logger.LogInformation(
                "Compacted {Tables} table(s) after deleting earlier agents' rows: {MegabytesBefore} MB on disk before, {MegabytesAfter} MB after.",
                compactedTables,
                Math.Round(bytesBefore / Megabyte, 1),
                Math.Round(bytesAfter / Megabyte, 1));
        }
    }

    /// <summary>Deletes the other agents' rows from one table; 0 when there were none, or the delete failed.</summary>
    private static async Task<int> DeleteAsync(SpaceTradersDbContext db, ISqlGenerationHelper sql, string identifier, string table, ILogger logger, CancellationToken cancellationToken)
    {
        try
        {
            // The table and column names come from the model, as identifiers can't be parameters; the agent id is a parameter.
#pragma warning disable EF1002, S2077
            var deleted = await db.Database.ExecuteSqlRawAsync(
                $"DELETE FROM {identifier} WHERE {sql.DelimitIdentifier(nameof(Run.AgentId))} <> {{0}};",
                [db.AgentId],
                cancellationToken);
#pragma warning restore EF1002, S2077
            if (deleted > 0)
            {
                logger.LogInformation("Deleted {Rows} row(s) of earlier agents from {Table}.", deleted, table);
            }

            return deleted;
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError(exception, "Deleting earlier agents' rows from {Table} failed; the next start tries again.", table);
            return 0;
        }
    }

    /// <summary>
    /// B99: PostgreSQL keeps a deleted row's space for the table's next rows and never gives it
    /// back, so after a reset the database stayed at the earlier run's size, and the size guard's
    /// <c>DbSizeSoftLimit</c> with it. <c>VACUUM FULL</c> writes the table and its indexes again
    /// with only the rows that are left. It locks the table while it runs, which here, during the
    /// bootstrap and right after the delete, costs seconds: the table holds no more than the new
    /// agent's first rows. A table with nothing deleted isn't rewritten. When it fails, the space
    /// stays the table's, for its next rows, until the next reset.
    /// </summary>
    private static async Task<Compaction> CompactAsync(SpaceTradersDbContext db, string identifier, string table, ILogger logger, CancellationToken cancellationToken)
    {
        try
        {
            var before = await TableBytesAsync(db, identifier, cancellationToken);
            // The table name comes from the model; VACUUM takes no parameters.
#pragma warning disable EF1002, S2077
            await db.Database.ExecuteSqlRawAsync($"VACUUM (FULL, ANALYZE) {identifier};", cancellationToken);
#pragma warning restore EF1002, S2077
            var after = await TableBytesAsync(db, identifier, cancellationToken);
            return new Compaction(true, before, after);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(exception, "Compacting {Table} after deleting earlier agents' rows failed; its space stays reserved for its next rows.", table);
            return new Compaction(false, 0, 0);
        }
    }

    /// <summary>The table with its indexes and TOAST, on disk.</summary>
    private static Task<long> TableBytesAsync(SpaceTradersDbContext db, string identifier, CancellationToken cancellationToken)
        => db.Database
            .SqlQuery<long>($"SELECT pg_total_relation_size({identifier}::regclass) AS \"Value\"")
            .SingleAsync(cancellationToken);

    private readonly record struct Compaction(bool Done, long BytesBefore, long BytesAfter);
}
