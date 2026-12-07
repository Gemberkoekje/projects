namespace GemberFit.test.Planning;

public sealed class ExerciseLibrary_specs
{
    private static ExerciseLibrary Library => ExerciseLibrary.Default;

    [Test]
    public void the_embedded_library_follows_the_rules()
    {
        Library.Validate().IsValid.Should().BeTrue();
    }

    [Test]
    public void it_has_the_brief_s_seven_ladders_and_a_cool_down()
    {
        Library.Ladder(Pattern.Push).Should().HaveCount(4);
        Library.Ladder(Pattern.Legs).Should().HaveCount(5);
        Library.Ladder(Pattern.Hinge).Should().HaveCount(4);
        Library.Ladder(Pattern.Pull).Should().HaveCount(4);
        Library.Ladder(Pattern.Core).Should().HaveCount(4);
        Library.Ladder(Pattern.Calves).Should().HaveCount(3);
        Library.Ladder(Pattern.Cardio).Should().HaveCount(3);
        Library.Ladder(Pattern.CoolDown).Should().ContainSingle();
    }

    [Test]
    public void every_ladder_starts_at_the_bottom()
    {
        foreach (var pattern in Enum.GetValues<Pattern>().Where(pattern => pattern != Pattern.None))
        {
            Library.StartOf(pattern).Level.Should().Be(1, $"the {pattern} ladder starts at the bottom (D39)");
        }
    }

    [Test]
    public void nothing_is_done_on_the_floor()
    {
        Library.All.Should().NotContain(exercise => exercise.Position == Position.None);
        Library.All.Select(exercise => exercise.Position).Distinct().Should().BeSubsetOf([Position.Standing, Position.Chair, Position.Bed]);
    }

    [Test]
    public void the_easier_version_is_one_rung_down()
    {
        Library.TryGet("push-table", out var table).Should().BeTrue();
        Library.Easier(table).Id.Should().Be("push-counter");
    }

    [Test]
    public void at_the_bottom_the_easier_version_is_the_exercise_itself()
    {
        Library.TryGet("core-wall-plank", out var plank).Should().BeTrue();
        Library.Easier(plank).Should().BeSameAs(plank);
    }

    [Test]
    public void an_unknown_id_is_not_found()
    {
        Library.TryGet("push-floor", out _).Should().BeFalse();
    }

    [Test]
    public void a_broken_file_is_refused_with_its_reasons()
    {
        var json = """
            { "exercises": [
              { "id": "Push Wall", "name": "", "how": "x", "where": "x", "pattern": "push", "level": 2, "start": false,
                "metric": "seconds", "min": 5, "max": 3, "secondsPerRep": 3, "perSide": false, "position": "standing", "equipment": "wall" }
            ] }
            """;

        var library = ExerciseLibrary.Parse(json);

        library.IsValid.Should().BeFalse();
        library.Errors.Select(error => error.Message).Should().Contain(message => message.Contains("not lower-case words", StringComparison.Ordinal))
            .And.Contain(message => message.Contains("needs a name", StringComparison.Ordinal))
            .And.Contain(message => message.Contains("1 ≤ min ≤ max", StringComparison.Ordinal))
            .And.Contain(message => message.Contains("seconds per repetition", StringComparison.Ordinal))
            .And.Contain(message => message.Contains("levels are not 1 to 1", StringComparison.Ordinal))
            .And.Contain(message => message.Contains("no Legs ladder", StringComparison.Ordinal));
    }

    [Test]
    public void an_unknown_field_is_a_typo_and_refused()
    {
        ExerciseLibrary.Parse("""{ "exercises": [ { "id": "push-wall", "nmae": "x" } ] }""").IsValid.Should().BeFalse();
    }
}
