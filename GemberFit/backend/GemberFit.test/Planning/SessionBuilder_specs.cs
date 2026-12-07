using static GemberFit.test.TestHelpers.ModelFixtures;
using static GemberFit.test.TestHelpers.PlanFixtures;

namespace GemberFit.test.Planning;

public sealed class SessionBuilder_specs
{
    private static PlanDay Day(ExerciseLibrary library) => new PlanDay(new PlanningHistory { Today = Monday }, library, Numbers, Settings);

    private static PlannedSession Proposal(int minutes) => SessionBuilder.Proposal(Day(Library), minutes);

    [TestCase(10)]
    [TestCase(12)]
    [TestCase(15)]
    [TestCase(20)]
    [TestCase(23)]
    [TestCase(30)]
    [TestCase(45)]
    public void the_length_shown_is_the_minutes_asked_or_one_less(int minutes)
    {
        Proposal(minutes).Minutes.Should().BeInRange(minutes - 1, minutes);
    }

    [Test]
    public void the_steps_add_up_to_the_length()
    {
        var session = Proposal(23);

        session.Steps.Sum(step => step.Seconds).Should().Be(session.Seconds);
        session.Minutes.Should().Be((int)Math.Round(session.Seconds / 60.0, MidpointRounding.AwayFromZero));
    }

    [Test]
    public void it_starts_with_the_warm_up_and_ends_with_the_cool_down_after_a_set()
    {
        var session = Proposal(15);

        session.Steps[0].Should().Be(new PlanStep { Kind = PlanStepKind.WarmUp, Seconds = 120, ExerciseId = "cardio-march" });
        session.Steps[^1].Should().Be(new PlanStep { Kind = PlanStepKind.CoolDown, Seconds = 120, ExerciseId = "cooldown-march" });
        session.Steps[^2].Kind.Should().Be(PlanStepKind.Set);
        session.WarmUp.Should().BeEquivalentTo(new { Id = "cardio-march", Metric = Metric.Seconds, Target = 120 });
    }

    [Test]
    public void rest_is_30_seconds_after_an_exercise_and_a_minute_after_a_round()
    {
        var steps = Proposal(15).Steps;

        steps.Take(12).Select(step => (step.Kind, step.Seconds)).Should().Equal(
            (PlanStepKind.WarmUp, 120),
            (PlanStepKind.Set, 34),
            (PlanStepKind.Rest, 30),
            (PlanStepKind.Set, 34),
            (PlanStepKind.Rest, 30),
            (PlanStepKind.Set, 34),
            (PlanStepKind.Rest, 30),
            (PlanStepKind.Set, 34),
            (PlanStepKind.Rest, 30),
            (PlanStepKind.Set, 30),
            (PlanStepKind.Rest, 60),
            (PlanStepKind.Set, 34));
    }

    [Test]
    public void the_last_round_may_be_partial()
    {
        // 10 minutes: one round of five, then push-ups once more.
        var session = Proposal(10);

        session.Rounds.Should().Be(2);
        session.Items.Select(item => item.Sets).Should().Equal(2, 1, 1, 1, 1);
        session.Steps.Last(step => step.Kind == PlanStepKind.Set).Should().BeEquivalentTo(new { ExerciseId = "push-wall", Round = 2, Set = 2 });
    }

    [Test]
    public void the_first_round_is_always_whole()
    {
        var session = Proposal(5);

        session.Items.Should().HaveCount(5).And.OnlyContain(item => item.Sets == 1);
    }

    [Test]
    public void calves_join_from_20_minutes()
    {
        Proposal(19).Items.Should().NotContain(item => item.Exercise.Id == "calves-counter");
        Proposal(20).Items[^1].Exercise.Id.Should().Be("calves-counter");
    }

    [Test]
    public void a_one_sided_set_takes_both_sides()
    {
        // Split squats: 6 repetitions × 3 seconds × 2 sides + 10 to get ready.
        var session = SessionBuilder.Proposal(Day(StartingAt("legs-split-squat")), 10);

        session.Steps.First(step => step.ExerciseId == "legs-split-squat").Seconds.Should().Be(46);
    }

    [Test]
    public void every_exercise_of_the_session_carries_the_library_s_texts()
    {
        var session = Proposal(20);
        var exercises = session.Items.SelectMany(item => new[] { item.Exercise, item.Easier }).Append(session.WarmUp).Append(session.CoolDown);

        foreach (var exercise in exercises)
        {
            Library.TryGet(exercise.Id, out var source).Should().BeTrue();
            exercise.Should().BeEquivalentTo(new { source.How, source.Setup, source.Steps, source.Watch }, $"the player shows {exercise.Id} from the cached plan (D51)");
        }
    }
}
