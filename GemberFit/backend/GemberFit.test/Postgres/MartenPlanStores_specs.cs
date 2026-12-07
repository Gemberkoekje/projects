using GemberFit.infrastructure.Adapters;
using GemberFit.infrastructure.MartenDb;
using Marten;
using Testcontainers.PostgreSql;
using static GemberFit.test.TestHelpers.ModelFixtures;
using static GemberFit.test.TestHelpers.PlanFixtures;

namespace GemberFit.test.Postgres;

/// <summary>The plan and the training events on a real PostgreSQL.</summary>
[NonParallelizable]
public sealed class MartenPlanStores_specs : IAsyncDisposable
{
    private readonly PostgreSqlContainer postgres = new PostgreSqlBuilder("postgres:17").Build();

    [OneTimeSetUp]
    public Task StartAsync() => postgres.StartAsync();

    [OneTimeTearDown]
    public async Task StopAsync() => await postgres.DisposeAsync();

    /// <inheritdoc />
    public ValueTask DisposeAsync() => postgres.DisposeAsync();

    [Test]
    public async Task a_plan_comes_back_whole()
    {
        using var documents = NewDocumentStore();
        var store = new MartenPlanStore(documents);
        var plan = Make(new PlanningHistory { Today = Monday, Metrics = Ready(Monday, 80), Sessions = Daily(Monday.AddDays(-1), 6).ToArray() });

        await store.SaveAsync(plan);
        var loaded = await store.GetAsync(Monday);

        loaded.IsValid.Should().BeTrue();
        loaded.Value.Should().BeEquivalentTo(plan);
        loaded.Value.SameContentAs(plan).Should().BeTrue();
        loaded.Value.Session.Steps.Should().HaveCount(plan.Session.Steps.Count);
    }

    [Test]
    public async Task a_day_without_a_plan_is_an_error()
    {
        using var documents = NewDocumentStore();

        (await new MartenPlanStore(documents).GetAsync(Monday)).IsValid.Should().BeFalse();
    }

    [Test]
    public async Task saving_a_new_version_replaces_the_old()
    {
        using var documents = NewDocumentStore();
        var store = new MartenPlanStore(documents);
        var plan = Make(new PlanningHistory { Today = Monday });

        await store.SaveAsync(plan);
        await store.SaveAsync(plan with { Version = 2, Done = true });

        (await store.GetAsync(Monday)).Value.Should().BeEquivalentTo(new { Version = 2, Done = true });
    }

    [Test]
    public async Task a_session_log_comes_back_whole_and_a_resend_replaces_it()
    {
        using var documents = NewDocumentStore();
        var store = new MartenEventStore(documents);
        var log = Played(Monday, 6, outcome: SessionOutcome.Stopped, exercises: Did("core-wall-plank", 20, 4)) with
        {
            Stop = new SessionStop { Reason = StopReason.Unwell, AtSecond = 360, ExerciseId = "core-wall-plank" },
            ReceivedOn = At(Monday, 19),
        };

        await store.SaveAsync(new TrainingEvents { Sessions = [log] });
        await store.SaveAsync(new TrainingEvents { Sessions = [log with { ReceivedOn = At(Monday, 20) }] });

        var history = await store.HistoryAsync();
        history.Sessions.Should().ContainSingle().Which.Should().BeEquivalentTo(log with { ReceivedOn = At(Monday, 20) });
        history.Sessions[0].StartedAt.Offset.Should().Be(TimeSpan.FromHours(1), "the log keeps the phone's offset");
    }

    [Test]
    public async Task the_history_holds_every_event_in_time_order()
    {
        using var documents = NewDocumentStore();
        var store = new MartenEventStore(documents);

        await store.SaveAsync(new TrainingEvents
        {
            Sessions = [Played(Monday, 10), Played(Monday.AddDays(-2), 10)],
            FeelFines = [new FeelFine { Id = "fine-1", At = At(Monday, 8) }],
        });

        var history = await store.HistoryAsync();
        history.Sessions.Select(log => log.PlanDate).Should().Equal(Monday.AddDays(-2), Monday);
        history.FeelFines.Should().ContainSingle().Which.Id.Should().Be("fine-1");
    }

    private DocumentStore NewDocumentStore() => DocumentStore.For(options =>
    {
        MartenSetup.Configure(options, postgres.GetConnectionString());
        options.DatabaseSchemaName = "spec_" + Guid.NewGuid().ToString("N");
    });
}
