using static GemberFit.test.TestHelpers.ModelFixtures;

namespace GemberFit.test.Queries;

[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public sealed class ModelQueries_specs
{
    private readonly InMemoryHealthDataStore healthData = new InMemoryHealthDataStore();
    private readonly InMemoryProfileStore profiles = new InMemoryProfileStore();
    private readonly InMemoryDailyMetricsStore metrics = new InMemoryDailyMetricsStore();

    [Test]
    public async Task metrics_come_back_for_the_range_asked()
    {
        await metrics.ReplaceAllAsync([Row(Saturday.AddDays(-2)), Row(Saturday.AddDays(-1)), Row(Saturday)]);

        var page = await new GetMetricsHandler(metrics).HandleAsync(new GetMetrics { From = Saturday.AddDays(-1), To = Saturday });

        page.Value.Days.Select(row => row.Date).Should().Equal(Saturday.AddDays(-1), Saturday);
    }

    [Test]
    public async Task without_a_range_every_day_comes_back()
    {
        await metrics.ReplaceAllAsync([Row(Saturday.AddDays(-1)), Row(Saturday)]);

        (await new GetMetricsHandler(metrics).HandleAsync(GetMetrics.All)).Value.Days.Should().HaveCount(2);
    }

    [Test]
    public async Task a_range_that_ends_before_it_starts_is_refused()
    {
        var page = await new GetMetricsHandler(metrics).HandleAsync(new GetMetrics { From = Saturday, To = Saturday.AddDays(-1) });

        page.IsValid.Should().BeFalse();
    }

    [Test]
    public async Task the_status_shows_the_estimate_from_the_age_at_once()
    {
        await profiles.SaveAsync(new Profile { Age = 40 });

        (await Status()).MaxHeartRate.Should().Be(new MaxHeartRate { Value = 180, Source = MaxHeartRateSource.Estimated });
    }

    [Test]
    public async Task the_status_shows_what_the_band_measured_when_that_is_higher()
    {
        await profiles.SaveAsync(new Profile { Age = 40 });
        await metrics.ReplaceAllAsync([Row(Saturday) with { MaxHeartRate = 186, MaxHeartRateSource = MaxHeartRateSource.Measured }]);

        (await Status()).MaxHeartRate.Should().Be(new MaxHeartRate { Value = 186, Source = MaxHeartRateSource.Measured });
    }

    [Test]
    public async Task without_an_age_the_status_shows_the_default()
    {
        (await Status()).MaxHeartRate.Source.Should().Be(MaxHeartRateSource.Default);
    }

    private static DailyMetrics Row(DateOnly date) => new DailyMetrics { Id = DailyMetrics.IdFor(date), Date = date, ModelVersion = DailyModel.Version };

    private Task<SyncStatus> Status() => new GetSyncStatusHandler(healthData, profiles, metrics, Settings).HandleAsync(new GetSyncStatus());
}
