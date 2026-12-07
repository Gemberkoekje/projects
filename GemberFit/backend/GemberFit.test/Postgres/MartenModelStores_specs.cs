using GemberFit.infrastructure.Adapters;
using GemberFit.infrastructure.MartenDb;
using Marten;
using Testcontainers.PostgreSql;
using static GemberFit.test.TestHelpers.ModelFixtures;

namespace GemberFit.test.Postgres;

/// <summary>The model's documents on a real PostgreSQL: the rows per day, the profile, and the history read.</summary>
[NonParallelizable]
public sealed class MartenModelStores_specs : IAsyncDisposable
{
    private readonly PostgreSqlContainer postgres = new PostgreSqlBuilder("postgres:17").Build();

    [OneTimeSetUp]
    public Task StartAsync() => postgres.StartAsync();

    [OneTimeTearDown]
    public async Task StopAsync() => await postgres.DisposeAsync();

    /// <inheritdoc />
    public ValueTask DisposeAsync() => postgres.DisposeAsync();

    [Test]
    public async Task a_row_comes_back_with_every_field()
    {
        using var documents = NewDocumentStore();
        var store = new MartenDailyMetricsStore(documents);
        var row = Run(QuietDay(Saturday), DayAfter(Saturday))[0] with { StepLockMinutes = 4, LoadSource = LoadSource.HeartRateAndSteps };

        await store.ReplaceAllAsync([row]);

        (await store.ListAsync(Saturday, Saturday)).Should().Equal(row);
    }

    [Test]
    public async Task replacing_removes_the_days_that_are_gone()
    {
        using var documents = NewDocumentStore();
        var store = new MartenDailyMetricsStore(documents);
        await store.ReplaceAllAsync([Row(Saturday.AddDays(-2)), Row(Saturday.AddDays(-1)), Row(Saturday)]);

        await store.ReplaceAllAsync([Row(Saturday.AddDays(-1)) with { Load = 12 }, Row(Saturday)]);

        var rows = await store.ListAsync(DateOnly.MinValue, DateOnly.MaxValue);
        rows.Select(row => row.Date).Should().Equal(Saturday.AddDays(-1), Saturday);
        rows[0].Load.Should().Be(12);
    }

    [Test]
    public async Task replacing_with_nothing_removes_every_row()
    {
        using var documents = NewDocumentStore();
        var store = new MartenDailyMetricsStore(documents);
        await store.ReplaceAllAsync([Row(Saturday)]);

        await store.ReplaceAllAsync([]);

        (await store.ListAsync(DateOnly.MinValue, DateOnly.MaxValue)).Should().BeEmpty();
        (await store.LatestAsync()).IsValid.Should().BeFalse();
    }

    [Test]
    public async Task a_range_and_the_latest_follow_the_calendar()
    {
        using var documents = NewDocumentStore();
        var store = new MartenDailyMetricsStore(documents);
        var days = Enumerable.Range(0, 40).Select(offset => Row(new DateOnly(2026, 11, 20).AddDays(offset))).ToArray();
        await store.ReplaceAllAsync(days);

        var december = await store.ListAsync(new DateOnly(2026, 12, 01), new DateOnly(2026, 12, 07));

        december.Select(row => row.Date.Day).Should().Equal(1, 2, 3, 4, 5, 6, 7);
        (await store.LatestAsync()).Value.Date.Should().Be(new DateOnly(2026, 12, 29));
    }

    [Test]
    public async Task the_profile_is_empty_until_the_app_sends_one()
    {
        using var documents = NewDocumentStore();
        var store = new MartenProfileStore(documents);

        (await store.GetAsync()).Should().Be(Profile.Empty);

        await store.SaveAsync(new Profile { Age = 40, MaxHeartRateOverride = 190, StrengthPerWeek = 2 });
        await store.SaveAsync(new Profile { Age = 41, StrengthPerWeek = 2 });

        (await store.GetAsync()).Should().Be(new Profile { Age = 41, StrengthPerWeek = 2 });
    }

    [Test]
    public async Task the_history_leaves_out_records_deleted_in_Health_Connect()
    {
        using var documents = NewDocumentStore();
        var store = new MartenHealthDataStore(documents);
        await store.SaveAsync(new HealthDataBatch
        {
            Records = [Fixtures.HeartRate("hr-1"), Fixtures.HeartRate("hr-2"), Fixtures.Sleep(), Fixtures.Resting()],
            StepHours = [StepsHour.Create(Fixtures.Morning, new int[StepsHour.MinutesPerHour], Fixtures.Morning).Value],
        });
        await store.SaveAsync(new HealthDataBatch { DeletedIds = ["hr-1"] });

        var history = await store.HistoryAsync();

        history.HeartRates.Select(record => record.Id).Should().Equal("hr-2");
        history.SleepSessions.Should().ContainSingle();
        history.StepHours.Should().ContainSingle();
    }

    private static DailyMetrics Row(DateOnly date) => new DailyMetrics { Id = DailyMetrics.IdFor(date), Date = date, ModelVersion = DailyModel.Version };

    private DocumentStore NewDocumentStore() => DocumentStore.For(options =>
    {
        MartenSetup.Configure(options, postgres.GetConnectionString());
        options.DatabaseSchemaName = "spec_" + Guid.NewGuid().ToString("N");
    });
}
