using GemberFit.infrastructure.Adapters;
using GemberFit.infrastructure.MartenDb;
using Marten;
using Marten.Linq.SoftDeletes;
using Testcontainers.PostgreSql;

namespace GemberFit.test.Postgres;

/// <summary>
/// The store on a real PostgreSQL, through the real Marten set-up: records keep their kind and
/// their zone offset, retries and deletions behave, and "latest" means the latest moment.
/// </summary>
[NonParallelizable]
public sealed class MartenHealthDataStore_specs : IAsyncDisposable
{
    private readonly PostgreSqlContainer postgres = new PostgreSqlBuilder("postgres:17").Build();

    [OneTimeSetUp]
    public Task StartAsync() => postgres.StartAsync();

    [OneTimeTearDown]
    public async Task StopAsync() => await postgres.DisposeAsync();

    /// <inheritdoc />
    public ValueTask DisposeAsync() => postgres.DisposeAsync();

    [Test]
    public async Task a_record_uploaded_twice_is_kept_once_with_its_offset()
    {
        using var documents = NewDocumentStore();
        var store = new MartenHealthDataStore(documents);
        var batch = new HealthDataBatch { Records = [Fixtures.HeartRate()] };

        await store.SaveAsync(batch);
        await store.SaveAsync(batch);

        await using var session = documents.QuerySession();
        var stored = (await session.Query<HeartRate>().ToListAsync()).Single();
        stored.Start.Offset.Should().Be(TimeSpan.FromHours(1));
        stored.Samples.Select(sample => sample.Bpm).Should().Equal(72, 75, 131);
    }

    [Test]
    public async Task each_kind_of_record_comes_back_as_itself()
    {
        using var documents = NewDocumentStore();
        var store = new MartenHealthDataStore(documents);

        await store.SaveAsync(new HealthDataBatch
        {
            Records =
            [
                Fixtures.HeartRate(),
                Fixtures.Resting(),
                Fixtures.Sleep(),
                new HeartRateVariability { Id = "hrv-1", Origin = "com.mi.health", Start = Fixtures.Morning, End = Fixtures.Morning, RmssdMillis = 41.5 },
                new ExerciseSession { Id = "ex-1", Origin = "com.mi.health", Start = Fixtures.Morning, End = Fixtures.Morning.AddMinutes(20), ExerciseType = 79 },
            ],
        });

        await using var session = documents.QuerySession();
        (await session.Query<HealthRecord>().ToListAsync()).Select(record => record.GetType()).Should().BeEquivalentTo(
            [typeof(HeartRate), typeof(RestingHeartRate), typeof(SleepSession), typeof(HeartRateVariability), typeof(ExerciseSession)]);
        (await store.StatusAsync()).Where(status => status.Type != RecordType.Steps).Should().OnlyContain(status => status.Count == 1);
    }

    [Test]
    public async Task a_deletion_marks_a_record_deleted_whatever_its_kind()
    {
        using var documents = NewDocumentStore();
        var store = new MartenHealthDataStore(documents);
        await store.SaveAsync(new HealthDataBatch { Records = [Fixtures.Sleep(), Fixtures.Resting(), Fixtures.HeartRate()] });

        await store.SaveAsync(new HealthDataBatch { DeletedIds = ["sleep-1", "rest-1", "never-seen"] });

        await using var session = documents.QuerySession();
        (await session.Query<HealthRecord>().ToListAsync()).Select(record => record.Id).Should().Equal("hr-1");
        (await session.Query<HealthRecord>().Where(record => record.IsDeleted()).ToListAsync()).Select(record => record.Id).Should().BeEquivalentTo("sleep-1", "rest-1");
        var status = await store.StatusAsync();
        status.Single(line => line.Type == RecordType.Sleep).Count.Should().Be(0);
        status.Single(line => line.Type == RecordType.HeartRate).Count.Should().Be(1);
    }

    [Test]
    public async Task a_record_uploaded_again_after_its_deletion_is_back()
    {
        using var documents = NewDocumentStore();
        var store = new MartenHealthDataStore(documents);
        await store.SaveAsync(new HealthDataBatch { Records = [Fixtures.HeartRate()] });
        await store.SaveAsync(new HealthDataBatch { DeletedIds = ["hr-1"] });

        await store.SaveAsync(new HealthDataBatch { Records = [Fixtures.HeartRate("hr-1", 99)] });

        await using var session = documents.QuerySession();
        (await session.Query<HeartRate>().ToListAsync()).Single().Samples.Select(sample => sample.Bpm).Should().Equal(99);
    }

    [Test]
    public async Task a_record_stored_and_deleted_in_one_batch_is_gone()
    {
        using var documents = NewDocumentStore();
        var store = new MartenHealthDataStore(documents);

        await store.SaveAsync(new HealthDataBatch { Records = [Fixtures.HeartRate()], DeletedIds = ["hr-1"] });

        await using var session = documents.QuerySession();
        (await session.Query<HealthRecord>().ToListAsync()).Should().BeEmpty();
    }

    [Test]
    public async Task the_latest_record_is_the_latest_moment_whatever_its_offset()
    {
        using var documents = NewDocumentStore();
        var store = new MartenHealthDataStore(documents);

        // 10:30+02:00 is 08:30 UTC, earlier than 09:45+01:00 (08:45 UTC), though it sorts later as text.
        var summer = Fixtures.Resting("rest-a") with { Start = new DateTimeOffset(2026, 12, 05, 10, 30, 00, TimeSpan.FromHours(2)) };
        var winter = Fixtures.Resting("rest-b") with { Start = new DateTimeOffset(2026, 12, 05, 09, 45, 00, TimeSpan.FromHours(1)) };
        await store.SaveAsync(new HealthDataBatch { Records = [summer with { End = summer.Start }, winter with { End = winter.Start }] });

        var status = (await store.StatusAsync()).Single(line => line.Type == RecordType.RestingHeartRate);

        status.Count.Should().Be(2);
        status.Latest.UtcDateTime.Should().Be(winter.Start.UtcDateTime);
    }

    [Test]
    public async Task an_hour_of_steps_is_replaced_as_a_whole()
    {
        using var documents = NewDocumentStore();
        var store = new MartenHealthDataStore(documents);
        var minutes = new int[StepsHour.MinutesPerHour];
        minutes[10] = 5;

        await store.SaveAsync(new HealthDataBatch { StepHours = [Hour(Enumerable.Repeat(90, StepsHour.MinutesPerHour).ToArray())] });
        await store.SaveAsync(new HealthDataBatch { StepHours = [Hour(minutes)] });

        await using var session = documents.QuerySession();
        (await session.Query<StepsHour>().ToListAsync()).Single().Minutes.Sum().Should().Be(5);
        (await store.StatusAsync()).Single(line => line.Type == RecordType.Steps).Latest.Should().Be(Fixtures.Morning.AddMinutes(11));
    }

    private static StepsHour Hour(int[] minutes) => StepsHour.Create(Fixtures.Morning, minutes, Fixtures.Morning).Value;

    /// <summary>A store on its own schema, so no spec sees another's documents.</summary>
    private DocumentStore NewDocumentStore() => DocumentStore.For(options =>
    {
        MartenSetup.Configure(options, postgres.GetConnectionString());
        options.DatabaseSchemaName = "spec_" + Guid.NewGuid().ToString("N");
    });
}
