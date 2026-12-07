namespace GemberFit.test.Commands;

/// <summary>A fresh store per spec: NUnit otherwise shares one instance, and with it the field, across the fixture.</summary>
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public sealed class IngestBatch_specs
{
    private readonly InMemoryHealthDataStore store = new InMemoryHealthDataStore();

    [Test]
    public async Task a_retried_batch_changes_nothing()
    {
        var batch = new IngestBatch { Records = [Fixtures.HeartRate(), Fixtures.Sleep()], StepHours = [Fixtures.Hour(Fixtures.Morning)] };

        (await Fixtures.Handler(store).HandleAsync(batch)).IsValid.Should().BeTrue();
        (await Fixtures.Handler(store).HandleAsync(batch)).IsValid.Should().BeTrue();

        store.Records.Should().HaveCount(2);
        store.Hours.Should().ContainSingle();
    }

    [Test]
    public async Task a_record_deleted_in_Health_Connect_is_removed()
    {
        await Fixtures.Handler(store).HandleAsync(new IngestBatch { Records = [Fixtures.HeartRate("hr-1"), Fixtures.HeartRate("hr-2")] });

        var receipt = await Fixtures.Handler(store).HandleAsync(new IngestBatch { Deleted = ["hr-1", "never-seen"] });

        receipt.Value.Deleted.Should().Be(2);
        store.Records.Select(record => record.Id).Should().Equal("hr-2");
    }

    [Test]
    public async Task a_stored_batch_asks_for_a_recompute()
    {
        var trigger = new CountingTrigger();

        await Fixtures.Handler(store, trigger).HandleAsync(new IngestBatch { StepHours = [Fixtures.Hour(Fixtures.Morning)] });

        trigger.Requests.Should().Be(1);
    }

    [Test]
    public async Task an_empty_batch_does_not_ask_for_a_recompute()
    {
        var trigger = new CountingTrigger();

        await Fixtures.Handler(store, trigger).HandleAsync(new IngestBatch());

        trigger.Requests.Should().Be(0);
    }

    [Test]
    public async Task a_record_changed_and_then_deleted_in_one_batch_is_gone()
    {
        await Fixtures.Handler(store).HandleAsync(new IngestBatch { Records = [Fixtures.HeartRate()], Deleted = ["hr-1"] });

        store.Records.Should().BeEmpty();
    }

    [Test]
    public async Task the_last_copy_of_a_record_in_a_batch_counts()
    {
        var receipt = await Fixtures.Handler(store).HandleAsync(new IngestBatch
        {
            Records = [Fixtures.HeartRate("hr-1", 70), Fixtures.HeartRate("hr-1", 80, 81)],
        });

        receipt.Value.Records.Should().Be(1);
        store.Records.Cast<HeartRate>().Single().Samples.Select(sample => sample.Bpm).Should().Equal(80, 81);
    }

    [Test]
    public async Task one_bad_part_refuses_the_whole_batch()
    {
        var shortHour = new StepsHourUpload { Start = Fixtures.Morning, Minutes = new int[59] };

        var receipt = await Fixtures.Handler(store).HandleAsync(new IngestBatch { Records = [Fixtures.HeartRate()], StepHours = [shortHour] });

        receipt.IsValid.Should().BeFalse();
        store.Saves.Should().Be(0);
    }

    [Test]
    public async Task what_arrives_is_stamped_with_the_time_it_arrived()
    {
        using (Clock.SetTimeForCurrentContext(() => Fixtures.Now))
        {
            await Fixtures.Handler(store).HandleAsync(new IngestBatch { Records = [Fixtures.Sleep()], StepHours = [Fixtures.Hour(Fixtures.Morning)] });
        }

        store.Records.Single().ReceivedOn.Should().Be(new DateTimeOffset(Fixtures.Now));
        store.Hours.Single().ReceivedOn.Should().Be(new DateTimeOffset(Fixtures.Now));
    }

    [Test]
    public async Task an_hour_of_steps_is_replaced_as_a_whole()
    {
        await Fixtures.Handler(store).HandleAsync(new IngestBatch { StepHours = [Fixtures.Hour(Fixtures.Morning, stepsPerMinute: 90)] });
        await Fixtures.Handler(store).HandleAsync(new IngestBatch { StepHours = [Fixtures.Hour(Fixtures.Morning, stepsPerMinute: 0)] });

        store.Hours.Single().Minutes.Sum().Should().Be(0);
    }
}
