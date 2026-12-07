namespace GemberFit.test.Queries;

[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public sealed class GetExercises_specs
{
    private readonly InMemoryProfileStore profiles = new InMemoryProfileStore();

    [Test]
    public async Task every_exercise_comes_back_by_ladder_from_easy_to_hard()
    {
        var list = await List();

        list.Exercises.Should().HaveCount(32);
        list.Exercises.Select(exercise => (exercise.Pattern, exercise.Level)).Should().BeInAscendingOrder();
        list.Exercises[0].Id.Should().Be("push-wall");
        list.Exercises[^1].Id.Should().Be("cooldown-march");
    }

    [Test]
    public async Task each_exercise_carries_its_texts()
    {
        var wall = (await List()).Exercises.Single(exercise => exercise.Id == "push-wall");

        wall.Setup.Should().StartWith("Sta een grote stap van de muur.");
        wall.Steps.Should().HaveCount(2);
        wall.Watch.Should().HaveCount(2);
        wall.Should().BeEquivalentTo(new { Pattern = Pattern.Push, Level = 1, Metric = Metric.Reps, SecondsPerRep = 3, Equipment = Equipment.Wall });
    }

    [Test]
    public async Task without_equipment_each_ladder_trains_one_rung_that_needs_none()
    {
        var list = await List();

        var current = list.Exercises.Where(exercise => exercise.Current).ToArray();
        current.Select(exercise => exercise.Pattern).Should().OnlyHaveUniqueItems().And.HaveCount(8);
        current.Should().OnlyContain(exercise => exercise.Available && !Gear.IsSwitchable(exercise.Equipment));
        current.Single(exercise => exercise.Pattern == Pattern.Pull).Id.Should().Be("pull-prone-y");
    }

    [Test]
    public async Task an_exercise_whose_equipment_is_off_is_not_available()
    {
        var list = await List();

        list.Exercises.Where(exercise => !exercise.Available).Select(exercise => exercise.Equipment).Distinct()
            .Should().BeEquivalentTo([Equipment.Mat, Equipment.Ring, Equipment.Band, Equipment.BandWithDoorAnchor]);
        list.Exercises.Should().OnlyContain(exercise => exercise.Available == !Gear.IsSwitchable(exercise.Equipment));
    }

    [Test]
    public async Task with_the_fitness_ring_pull_trains_pulling_the_ring_apart()
    {
        await profiles.SaveAsync(new Profile { Age = 40, HasRing = true });

        var pull = (await List()).Exercises.Where(exercise => exercise.Pattern == Pattern.Pull).ToArray();

        pull.Single(exercise => exercise.Current).Id.Should().Be("pull-ring-apart");
        pull.Where(exercise => exercise.Available).Select(exercise => exercise.Id).Should().Equal("pull-prone-y", "pull-ring-apart");
    }

    [Test]
    public async Task with_a_mat_lying_down_moves_to_it_and_the_floor_rungs_open()
    {
        await profiles.SaveAsync(new Profile { Age = 40, HasMat = true });

        var list = await List();

        list.Exercises.Single(exercise => exercise.Id == "hinge-bridge").Where.Should().Be("Op de mat");
        list.Exercises.Single(exercise => exercise.Id == "push-knees").Available.Should().BeTrue();
    }

    private Task<ExerciseList> List() => new GetExercisesHandler(profiles, ExerciseLibrary.Default).HandleAsync(GetExercises.All);
}
