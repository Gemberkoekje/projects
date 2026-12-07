using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using SpaceTraders.Infrastructure.Persistence;

namespace SpaceTraders.Infrastructure.Tests;

/// <summary>
/// B99: PostgreSQL keeps the space of deleted rows for the table's next rows and doesn't give it back. After the reset of
/// 2026-12-06 the bootstrap deleted the earlier agent's 2.3 million price samples, and <c>market_price_samples</c> stayed
/// 979 MB on disk for 4,534 rows: the database stayed at 1,322 MB, the earlier run's peak, and <c>DbSizeSoftLimit</c>
/// stayed raised for a database that held a few megabytes. The cleanup gives a table it deleted rows from its space back.
/// </summary>
[Trait("Category", "Integration")]
public sealed class AgentDataCleanupIntegrationTests : IntegrationTestBase
{
    private const string EarlierAgent = "EARLIER@2026-09-20";

    [SkippableFact]
    public async Task DeleteOtherAgentsAsync_GivesTheSpaceOfTheEarlierAgentsRowsBack_AndKeepsTheActiveAgentsRows()
    {
        await InsertSamplesAsync(EarlierAgent, 100_000);
        await InsertSamplesAsync(Db.AgentId, 100);
        var before = await TableBytesAsync();

        await AgentDataCleanup.DeleteOtherAgentsAsync(Db, NullLogger.Instance, CancellationToken.None);

        (await Db.MarketPriceSamples.IgnoreQueryFilters().GroupBy(s => s.AgentId).Select(g => new { Agent = g.Key, Rows = g.Count() }).SingleAsync())
            .Should().Be(new { Agent = Db.AgentId, Rows = 100 });
        var after = await TableBytesAsync();
        before.Should().BeGreaterThan(10L * 1024 * 1024, "100,000 samples with their indexes take more than 10 MB");
        after.Should().BeLessThan(before / 20, "only the active agent's 100 samples are left");
    }

    [SkippableFact]
    public async Task DeleteOtherAgentsAsync_LeavesATableWithNothingToDeleteAsItIs()
    {
        // A restart within a run deletes nothing; rewriting the table then would lock it for nothing, at every start.
        await InsertSamplesAsync(Db.AgentId, 1_000);
        var file = await TableFileAsync();

        await AgentDataCleanup.DeleteOtherAgentsAsync(Db, NullLogger.Instance, CancellationToken.None);

        (await TableFileAsync()).Should().Be(file);
    }

    private Task InsertSamplesAsync(string agent, int rows)
        => ExecuteAsync(
            $"""
            INSERT INTO market_price_samples ("AgentId", "WaypointSymbol", "GoodSymbol", "ObservedAt", "PurchasePrice", "SellPrice", "Supply", "Activity", "TradeVolume")
            SELECT '{agent}', 'X1-AB-' || (s % 40), 'GOOD_' || (s % 10), timestamptz '2026-11-15 13:00:00+00' + s * interval '1 minute', 100, 90, 'MODERATE', 'GROWING', 60
            FROM generate_series(1, {rows}) s;
            """);

    /// <summary>The table with its indexes and TOAST, on disk.</summary>
    private Task<long> TableBytesAsync() => ScalarAsync<long>("SELECT pg_total_relation_size('market_price_samples')");

    /// <summary>The table's file: a rewrite (VACUUM FULL) gives it a new one.</summary>
    private Task<uint> TableFileAsync() => ScalarAsync<uint>("SELECT relfilenode FROM pg_class WHERE relname = 'market_price_samples'");

    private async Task ExecuteAsync(string sql)
    {
        await using var connection = await OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    private async Task<T> ScalarAsync<T>(string sql)
    {
        await using var connection = await OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        return (T)(await command.ExecuteScalarAsync())!;
    }

    private async Task<NpgsqlConnection> OpenAsync()
    {
        var connection = new NpgsqlConnection(Db.Database.GetConnectionString());
        await connection.OpenAsync();
        return connection;
    }
}
