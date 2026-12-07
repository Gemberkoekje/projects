using static GemberFit.test.TestHelpers.ModelFixtures;

namespace GemberFit.test.Commands;

[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public sealed class RecomputeMetrics_specs
{
    private readonly InMemoryHealthDataStore healthData = new InMemoryHealthDataStore();
    private readonly InMemoryProfileStore profiles = new InMemoryProfileStore();
    private readonly InMemoryDailyMetricsStore metrics = new InMemoryDailyMetricsStore();

    [Test]
    public async Task recomputing_twice_gives_the_same_rows_and_fingerprint()
    {
        await StoreAsync(WalkDay(Saturday, At(Saturday, 10), Enumerable.Repeat(120, 30).ToArray(), stepsPerMinute: 100));

        var first = await RecomputeAsync();
        var rows = metrics.Rows;
        var second = await RecomputeAsync();

        second.Value.Fingerprint.Should().Be(first.Value.Fingerprint).And.HaveLength(64);
        metrics.Rows.Should().Equal(rows);
    }

    [Test]
    public async Task the_receipt_names_the_days_and_the_model_version()
    {
        await StoreAsync(QuietDay(Saturday));

        var receipt = (await RecomputeAsync()).Value;

        receipt.Days.Should().Be(2);
        receipt.From.Should().Be(Saturday);
        receipt.To.Should().Be(Saturday.AddDays(1));
        receipt.ModelVersion.Should().Be(DailyModel.Version);
        metrics.Rows.Select(row => row.Complete).Should().Equal(true, false);
    }

    [Test]
    public async Task the_profile_sets_the_maximum_heart_rate()
    {
        await StoreAsync(QuietDay(Saturday));
        await profiles.SaveAsync(new Profile { Age = 40 });

        var receipt = (await RecomputeAsync()).Value;

        receipt.MaxHeartRate.Should().Be(new MaxHeartRate { Value = 180, Source = MaxHeartRateSource.Estimated });
        metrics.Rows.Should().AllSatisfy(row => row.MaxHeartRate.Should().Be(180));
    }

    [Test]
    public async Task without_data_there_are_no_rows()
    {
        var receipt = (await RecomputeAsync()).Value;

        receipt.Days.Should().Be(0);
        metrics.Replacements.Should().Be(1);
    }

    private async Task StoreAsync(HealthHistory history)
        => await healthData.SaveAsync(new HealthDataBatch
        {
            Records = [.. history.HeartRates, .. history.SleepSessions],
            StepHours = history.StepHours,
        });

    /// <summary>Runs the handler on the day after <see cref="Saturday"/>.</summary>
    private async Task<Result<RecomputeReceipt>> RecomputeAsync()
    {
        using (Clock.SetTimeForCurrentContext(() => DayAfter(Saturday).UtcDateTime))
        {
            return await Handler().HandleAsync(RecomputeMetrics.OnRequest);
        }
    }

    private RecomputeMetricsHandler Handler()
        => new RecomputeMetricsHandler(healthData, profiles, metrics, Settings, NullLogger<RecomputeMetricsHandler>.Instance);
}
