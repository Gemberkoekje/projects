using static GemberFit.test.TestHelpers.ModelFixtures;
using static GemberFit.test.TestHelpers.PlanFixtures;

namespace GemberFit.test.Training;

public sealed class SessionLog_specs
{
    [Test]
    public void a_completed_session_counts_its_planned_minutes()
    {
        var log = Played(Monday, 12) with { EndedAt = At(Monday, 18, 14) };

        log.MinutesDone().Should().Be(12);
    }

    [Test]
    public void a_stopped_session_counts_the_minutes_it_lasted()
    {
        var log = Played(Monday, 12, outcome: SessionOutcome.Stopped) with { EndedAt = At(Monday, 18, 7) };

        log.MinutesDone().Should().Be(7);
    }

    [Test]
    public void an_ended_session_counts_at_most_its_planned_minutes()
    {
        var log = Played(Monday, 12, outcome: SessionOutcome.Ended) with { EndedAt = At(Monday, 19) };

        log.MinutesDone().Should().Be(12);
    }

    [Test]
    public void a_whole_log_is_valid()
    {
        var log = Played(Monday, 10, exercises: Did("core-wall-plank", 20, 4));

        log.Validate().IsValid.Should().BeTrue();
    }

    [Test]
    public void a_stop_comes_with_a_reason_exactly_when_stopped()
    {
        var joint = new SessionStop { Reason = StopReason.Joint };
        var stoppedWithout = Played(Monday, 10, outcome: SessionOutcome.Stopped);
        var completedWith = Played(Monday, 10) with { Stop = joint };
        var stoppedWith = Played(Monday, 10, outcome: SessionOutcome.Stopped) with { Stop = joint };

        stoppedWithout.Validate().IsValid.Should().BeFalse();
        completedWith.Validate().IsValid.Should().BeFalse();
        stoppedWith.Validate().IsValid.Should().BeTrue();
    }

    [Test]
    public void a_broken_log_says_what_is_wrong()
    {
        var log = new SessionLog
        {
            StartedAt = At(Monday, 18),
            EndedAt = At(Monday, 17),
            PlannedMinutes = 200,
            Exercises = [new ExerciseLog { ExerciseId = "push-wall", Sets = [new SetLog { ExerciseId = "push-wall", Done = -1 }] }],
        };

        log.Validate().Errors.Select(error => error.PropertyName).Should().BeEquivalentTo(
            nameof(SessionLog.Id),
            nameof(SessionLog.PlanDate),
            nameof(SessionLog.StartedAt),
            nameof(SessionLog.PlannedMinutes),
            nameof(SessionLog.Exercises));
    }

    [Test]
    public void a_feel_fine_needs_an_id_and_a_time()
    {
        new FeelFine().Validate().Errors.Should().HaveCount(2);
        new FeelFine { Id = "fine-1", At = At(Monday, 8) }.Validate().IsValid.Should().BeTrue();
    }
}
