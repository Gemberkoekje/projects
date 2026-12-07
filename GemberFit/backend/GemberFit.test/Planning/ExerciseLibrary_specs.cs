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
        Library.Ladder(Pattern.Push).Should().HaveCount(5);
        Library.Ladder(Pattern.Legs).Should().HaveCount(5);
        Library.Ladder(Pattern.Hinge).Should().HaveCount(4);
        Library.Ladder(Pattern.Pull).Should().HaveCount(6);
        Library.Ladder(Pattern.Core).Should().HaveCount(5);
        Library.Ladder(Pattern.Calves).Should().HaveCount(3);
        Library.Ladder(Pattern.Cardio).Should().HaveCount(3);
        Library.Ladder(Pattern.CoolDown).Should().ContainSingle();
    }

    [Test]
    public void with_all_equipment_every_ladder_starts_at_the_bottom_but_pull_at_the_band()
    {
        foreach (var pattern in Enum.GetValues<Pattern>().Where(pattern => pattern is not Pattern.None and not Pattern.Pull))
        {
            Library.StartOf(pattern, Gear.All).Level.Should().Be(1, $"the {pattern} ladder starts at the bottom (D39)");
        }

        Library.StartOf(Pattern.Pull, Gear.All).Id.Should().Be("pull-band-row-light", "the rung below stands in for the band (D46)");
    }

    [Test]
    public void without_equipment_every_ladder_starts_at_a_rung_that_needs_none()
    {
        foreach (var pattern in Enum.GetValues<Pattern>().Where(pattern => pattern != Pattern.None))
        {
            Gear.IsSwitchable(Library.StartOf(pattern, Gear.Nothing).Equipment).Should().BeFalse($"the {pattern} ladder needs nothing to start");
        }

        Library.StartOf(Pattern.Pull, Gear.Nothing).Id.Should().Be("pull-prone-y");
    }

    [Test]
    public void with_a_fitness_ring_and_no_band_pull_starts_at_pulling_the_ring_apart()
    {
        Library.StartOf(Pattern.Pull, Gear.Nothing with { Ring = true }).Id.Should().Be("pull-ring-apart");
    }

    [Test]
    public void below_the_band_row_comes_the_ring_when_there_is_one_and_else_the_arm_raise()
    {
        Library.TryGet("pull-band-row-light", out var row).Should().BeTrue();

        Library.Easier(row, Gear.All).Id.Should().Be("pull-ring-apart");
        Library.Easier(row, Gear.All with { Ring = false }).Id.Should().Be("pull-prone-y");
    }

    [Test]
    public void a_band_without_a_door_anchor_is_not_enough_to_row()
    {
        Library.StartOf(Pattern.Pull, Gear.Nothing with { Band = true }).Id.Should().Be("pull-prone-y");
        Library.StartOf(Pattern.Pull, Gear.Nothing with { Band = true, DoorAnchor = true }).Id.Should().Be("pull-band-row-light");
    }

    [Test]
    public void a_start_that_needs_equipment_falls_back_to_the_nearest_rung_below_that_does_not()
    {
        PlanFixtures.StartingAt("core-bird-dog").StartOf(Pattern.Core, Gear.Nothing).Id.Should().Be("core-dead-bug");
        PlanFixtures.StartingAt("pull-band-row").StartOf(Pattern.Pull, Gear.Nothing).Id.Should().Be("pull-prone-y");
        PlanFixtures.StartingAt("core-bird-dog").StartOf(Pattern.Core, Gear.Nothing with { Mat = true }).Id.Should().Be("core-bird-dog");
    }

    [Test]
    public void the_floor_is_only_used_on_a_mat()
    {
        Library.All.Should().NotContain(exercise => exercise.Position == Position.None);
        Library.All.Select(exercise => exercise.Position).Distinct().Should().BeSubsetOf([Position.Standing, Position.Chair, Position.Bed, Position.Floor]);
        Library.All.Where(exercise => exercise.Position == Position.Floor).Should().OnlyContain(exercise => exercise.Equipment == Equipment.Mat);
    }

    [Test]
    public void every_exercise_lying_down_has_a_place_on_the_mat()
    {
        Library.All.Where(exercise => exercise.Position == Position.Bed).Should().OnlyContain(exercise => exercise.WhereOnMat == "Op de mat");
    }

    [Test]
    public void every_exercise_has_a_starting_position_2_to_4_steps_and_1_or_2_things_to_watch()
    {
        Library.All.Should().HaveCount(32);
        foreach (var exercise in Library.All)
        {
            exercise.Setup.Should().NotBeNullOrWhiteSpace($"{exercise.Id} says how to start (D47)");
            exercise.Steps.Should().HaveCountGreaterThanOrEqualTo(2).And.HaveCountLessThanOrEqualTo(4, $"{exercise.Id} has 2 to 4 steps");
            exercise.Watch.Should().HaveCountGreaterThanOrEqualTo(1).And.HaveCountLessThanOrEqualTo(2, $"{exercise.Id} has 1 or 2 things to watch");
        }
    }

    [Test]
    public void every_text_is_a_sentence_the_voice_can_read()
    {
        var texts = Library.All.SelectMany(exercise => new[] { exercise.How, exercise.Setup }.Concat(exercise.Steps).Concat(exercise.Watch));

        texts.Should().OnlyContain(text => text.Length > 0 && char.IsUpper(text[0]) && text.EndsWith('.') && text == text.Trim());
    }

    [Test]
    public void an_exercise_lying_down_names_no_bed_in_its_texts_because_it_moves_to_the_mat()
    {
        foreach (var exercise in Library.All.Where(exercise => exercise.Position == Position.Bed))
        {
            new[] { exercise.How, exercise.Setup }.Concat(exercise.Steps).Concat(exercise.Watch)
                .Should().NotContain(text => text.Contains("bed", StringComparison.OrdinalIgnoreCase), $"{exercise.Id} is done on the mat when there is one (D46)");
        }
    }

    [Test]
    public void with_a_mat_an_exercise_lying_down_is_done_on_it()
    {
        Library.TryGet("hinge-bridge", out var bridge).Should().BeTrue();

        bridge.WhereWith(Gear.Nothing).Should().Be("Op bed");
        bridge.WhereWith(Gear.Nothing with { Mat = true }).Should().Be("Op de mat");
    }

    [Test]
    public void the_easier_version_is_one_rung_down()
    {
        Library.TryGet("push-table", out var table).Should().BeTrue();
        Library.Easier(table, Gear.Nothing).Id.Should().Be("push-counter");
    }

    [Test]
    public void the_easier_version_skips_a_rung_the_user_lacks_the_equipment_for()
    {
        Library.TryGet("core-pallof", out var pallof).Should().BeTrue();

        Library.Easier(pallof, Gear.All).Id.Should().Be("core-bird-dog");
        Library.Easier(pallof, Gear.Nothing).Id.Should().Be("core-dead-bug");
    }

    [Test]
    public void at_the_bottom_the_easier_version_is_the_exercise_itself()
    {
        Library.TryGet("core-wall-plank", out var plank).Should().BeTrue();
        Library.Easier(plank, Gear.All).Should().BeSameAs(plank);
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
                "metric": "seconds", "min": 5, "max": 3, "secondsPerRep": 3, "perSide": false, "position": "bed", "equipment": "band" }
            ] }
            """;

        var library = ExerciseLibrary.Parse(json);

        library.IsValid.Should().BeFalse();
        library.Errors.Select(error => error.Message).Should().Contain(message => message.Contains("not lower-case words", StringComparison.Ordinal))
            .And.Contain(message => message.Contains("needs a name", StringComparison.Ordinal))
            .And.Contain(message => message.Contains("needs a starting position", StringComparison.Ordinal))
            .And.Contain(message => message.Contains("it needs 2 to 4", StringComparison.Ordinal))
            .And.Contain(message => message.Contains("it needs 1 or 2", StringComparison.Ordinal))
            .And.Contain(message => message.Contains("1 ≤ min ≤ max", StringComparison.Ordinal))
            .And.Contain(message => message.Contains("seconds per repetition", StringComparison.Ordinal))
            .And.Contain(message => message.Contains("place on the mat", StringComparison.Ordinal))
            .And.Contain(message => message.Contains("levels are not 1 to 1", StringComparison.Ordinal))
            .And.Contain(message => message.Contains("Push ladder needs equipment", StringComparison.Ordinal))
            .And.Contain(message => message.Contains("no Legs ladder", StringComparison.Ordinal));
    }

    [Test]
    public void the_floor_without_a_mat_is_refused()
    {
        var json = """
            { "exercises": [
              { "id": "push-floor", "name": "x", "how": "x", "where": "x", "pattern": "push", "level": 1, "start": true,
                "metric": "reps", "min": 5, "max": 8, "secondsPerRep": 3, "perSide": false, "position": "floor", "equipment": "nothing" }
            ] }
            """;

        ExerciseLibrary.Parse(json).Errors.Select(error => error.Message)
            .Should().Contain(message => message.Contains("the floor and the mat go together", StringComparison.Ordinal));
    }

    [Test]
    public void an_unknown_field_is_a_typo_and_refused()
    {
        ExerciseLibrary.Parse("""{ "exercises": [ { "id": "push-wall", "nmae": "x" } ] }""").IsValid.Should().BeFalse();
    }
}
