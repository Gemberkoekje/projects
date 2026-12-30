namespace GpuStick.Core.Test;

/// <summary>Jobs that need memory. The PC in these tests has 32 GB; see <see cref="Line" />.</summary>
public sealed class GpuLine_memory_specs
{
    private const bool Free = false;
    private const bool Blocked = true;

    private static readonly DateTimeOffset Noon = new(2026, 12, 28, 12, 00, 00, TimeSpan.FromHours(1));

    [Test]
    public void starts_tests_until_the_memory_is_used_up()
    {
        var line = Line(free: 12, Job("A", memory: 5), Job("B", memory: 5), Job("C", memory: 5));

        // 12 GB is free, so there is room for two.
        Heard(line.Decide(Free, Noon)).Should().Equal("A: Go", "B: Go");
        line.MemoryRoom().Should().Be(0);
    }

    [Test]
    public void lets_a_test_have_everything_that_is_free()
    {
        var line = Line(free: 9, Job("A", memory: 9));
        Heard(line.Decide(Free, Noon)).Should().Equal("A: Go");

        var tooSmall = Line(free: 8.9, Job("A", memory: 9));
        tooSmall.Decide(Free, Noon).Should().BeEmpty();
        tooSmall.IsShort(tooSmall.Waiting[0]).Should().BeTrue();
    }

    [Test]
    public void counts_what_a_running_test_has_yet_to_take_but_not_twice()
    {
        var a = Running("A", memory: 5);
        var line = Line(free: 8, a, Job("B", memory: 5));

        // A has taken 1 GB, so 4 more is to come: 8 - 4 leaves 4.
        line.Measured(Memory(free: 8, (a, 1)));
        line.Decide(Free, Noon).Should().BeEmpty();

        // A has it all now, and somebody closed a program.
        line.Measured(Memory(free: 5, (a, 5)));
        Heard(line.Decide(Free, Noon)).Should().Equal("B: Go");
    }

    [Test]
    public void counts_what_a_test_really_uses_when_that_is_more_than_it_said()
    {
        var a = Running("A", memory: 2);
        var line = Line(free: 4, a, Job("B", memory: 5));
        line.Measured(Memory(free: 4, (a, 8)));

        line.Decide(Free, Noon).Should().BeEmpty();
        line.MemoryRoom().Should().Be(0);
        line.Remove(line.Waiting[0].Id);
        line.MemoryRoom().Should().Be(4);
    }

    [Test]
    public void does_not_let_a_memory_test_and_a_gpu_job_wait_for_each_other()
    {
        var line = Line(free: 18, Running("Render", share: 100), Job("Benchmark", share: 100), Job("Test", memory: 5));

        Heard(line.Decide(Free, Noon)).Should().Equal("Test: Go");

        line.Remove(line.Running[0].Id);
        Heard(line.Decide(Free, Noon)).Should().Equal("Benchmark: Go");
    }

    [Test]
    public void lets_nobody_overtake_a_test_that_waits_for_memory()
    {
        var a = Running("A", memory: 10);
        var line = Line(free: 18, a, Job("Big", memory: 15), Job("Small", memory: 1));

        line.Decide(Free, Noon).Should().BeEmpty();
        line.MemoryRoom().Should().Be(0);

        line.Remove(a.Id);
        Heard(line.Decide(Free, Noon)).Should().Equal("Big: Go", "Small: Go");
    }

    [Test]
    public void lets_a_test_pass_a_job_that_waits_for_the_gpu()
    {
        var line = Line(free: 18, Running("Render", share: 100), Job("Next render", share: 40, memory: 10), Job("Test", memory: 10));

        Heard(line.Decide(Free, Noon)).Should().Equal("Test: Go");
    }

    [Test]
    public void keeps_the_gpu_and_the_memory_for_a_job_that_has_its_turn_but_waits_for_memory()
    {
        var test = Running("Test", memory: 10);
        var line = Line(free: 18, test, Job("Render", share: 40, memory: 10), Job("Benchmark", share: 100), Job("Small test", memory: 1));

        line.Decide(Free, Noon).Should().BeEmpty();

        line.Remove(test.Id);
        Heard(line.Decide(Free, Noon)).Should().Equal("Render: Go", "Small test: Go");
    }

    [Test]
    public void gives_the_memory_to_one_test_that_wants_it_to_itself()
    {
        var a = Running("A", memory: 1);
        var line = Line(free: 28, a, Job("Alone", memory: 1, memoryExclusive: true), Job("B", memory: 1), Job("Render", share: 100));

        // It waits for the other test, and only holds up tests that need memory.
        Heard(line.Decide(Free, Noon)).Should().Equal("Render: Go");
        line.HasRoomFor(line.Waiting[0]).Should().BeFalse();

        line.Remove(a.Id);
        Heard(line.Decide(Free, Noon)).Should().Equal("Alone: Go");
        line.MemoryRoom().Should().Be(0);

        line.Remove(line.Running[1].Id);
        Heard(line.Decide(Free, Noon)).Should().Equal("B: Go");
    }

    [Test]
    public void lets_a_test_run_next_to_a_job_that_has_only_the_gpu_to_itself()
    {
        var line = Line(free: 18, Running("Render", share: 100), Job("Test", memory: 5, memoryExclusive: true));

        Heard(line.Decide(Free, Noon)).Should().Equal("Test: Go");
    }

    [Test]
    public void lets_nobody_run_next_to_a_job_that_has_both_to_itself()
    {
        var line = Line(free: 18, Job("Benchmark", share: 100, memoryExclusive: true), Job("Render", share: 5), Job("Test", memory: 1));

        Heard(line.Decide(Free, Noon)).Should().Equal("Benchmark: Go");

        line.Remove(line.Running[0].Id);
        Heard(line.Decide(Free, Noon)).Should().Equal("Render: Go", "Test: Go");
    }

    [TestCase(5, 0)]
    [TestCase(0, 1)]
    public void starts_a_job_that_wants_both_to_itself_only_when_nothing_runs(int share, int memory)
    {
        var line = Line(free: 18, Running("A", share, memory), Job("Benchmark", share: 100, memoryExclusive: true));
        line.Decide(Free, Noon).Should().BeEmpty();

        line.Remove(line.Running[0].Id);
        Heard(line.Decide(Free, Noon)).Should().Equal("Benchmark: Go");
    }

    [Test]
    public void asks_the_user_when_their_own_programs_use_the_memory()
    {
        var line = Line(free: 5, Job("Test", memory: 12));

        line.Decide(Free, Noon).Should().BeEmpty();
        line.IsShort(line.Waiting[0]).Should().BeTrue();

        // It could be a short peak, so its session only asks after 10 minutes.
        line.Decide(Free, Noon.AddMinutes(10).AddSeconds(-1)).Should().BeEmpty();
        Heard(line.Decide(Free, Noon.AddMinutes(10))).Should().Equal("Test: Ask");
        line.Waiting.Should().BeEmpty();
    }

    [Test]
    public void starts_counting_again_when_there_was_enough_in_between()
    {
        var line = Line(free: 5, Running("A", memory: 1, memoryExclusive: true), Job("Test", memory: 12));
        line.Decide(Free, Noon);

        line.Measured(Memory(free: 18));
        line.Decide(Free, Noon.AddMinutes(9)).Should().BeEmpty();
        line.Measured(Memory(free: 5));

        line.Decide(Free, Noon.AddMinutes(11)).Should().BeEmpty();
        Heard(line.Decide(Free, Noon.AddMinutes(21))).Should().Equal("Test: Ask");
    }

    [Test]
    public void keeps_a_test_in_line_that_asked_the_user_until_there_is_enough_memory()
    {
        var line = Line(free: 5, Job("Test", RunMode.Wait, memory: 12));
        line.Decide(Free, Noon);
        line.Decide(Free, Noon.AddHours(5)).Should().BeEmpty();

        line.Measured(Memory(free: 12));
        Heard(line.Decide(Free, Noon.AddHours(6))).Should().Equal("Test: Go");
    }

    [Test]
    public void does_not_call_it_the_users_memory_when_another_test_has_it()
    {
        var a = Running("A", memory: 10);
        var line = Line(free: 3, a, Job("B", memory: 12));
        line.Measured(Memory(free: 3, (a, 10)));

        line.IsShort(line.Waiting[0]).Should().BeFalse();
        line.Decide(Free, Noon.AddHours(1)).Should().BeEmpty();
    }

    [Test]
    public void holds_nobody_up_while_the_user_has_to_make_room()
    {
        var line = Line(free: 5, Job("Big", memory: 12), Job("Small", memory: 5), Job("Render", share: 100));

        Heard(line.Decide(Free, Noon)).Should().Equal("Small: Go", "Render: Go");
    }

    [Test]
    public void starts_a_test_the_user_lets_run_with_too_little_memory()
    {
        var line = Line(free: 5, Job("Test", memory: 12));
        line.Decide(Free, Noon);
        line.HasRoomFor(line.Waiting[0]).Should().BeTrue();

        line.Let(line.Waiting[0].Id);

        Heard(line.Decide(Free, Noon)).Should().Equal("Test: Go");
    }

    [Test]
    public void lets_a_test_with_the_users_ok_wait_for_other_tests_first()
    {
        var a = Running("A", memory: 3);
        var line = Line(free: 5, a, Job("Test", RunMode.UserOk, memory: 12), Job("B", memory: 1));

        // The user's OK is about their own memory, not about that of another session.
        line.Decide(Free, Noon).Should().BeEmpty();
        line.HasRoomFor(line.Waiting[0]).Should().BeFalse();

        line.Remove(a.Id);
        Heard(line.Decide(Free, Noon)).Should().Equal("Test: Go");
    }

    [Test]
    public void asks_first_while_the_user_has_the_gpu()
    {
        var line = Line(free: 18);
        line.Add(Job("Test", memory: 5), Blocked).Should().Be(Verdict.Ask);

        line.Add(Job("In line", memory: 5), Free);
        line.Add(Job("In line and short", memory: 25), Free);
        Heard(line.Decide(Blocked, Noon)).Should().BeEquivalentTo("In line: Ask", "In line and short: Ask");
    }

    [Test]
    public void expects_a_test_to_start_when_another_one_gives_its_memory_back()
    {
        var a = Running("A", memory: 10);
        var line = Line(free: 3, a, Job("B", memory: 12), Job("Render", share: 100), Job("C", memory: 12));
        line.Measured(Memory(free: 3, (a, 10)));

        // Each takes 40 minutes. The render doesn't need memory.
        line.ExpectedStarts(Noon).Should().Equal(Noon.AddMinutes(40), Noon, Noon.AddMinutes(80));
    }

    [Test]
    public void tells_how_long_tests_take_together()
    {
        var a = Running("A", memory: 10);
        var line = Line(free: 3, a);
        line.Measured(Memory(free: 3, (a, 10)));

        line.Together([Job("B", memory: 6), Job("C", memory: 6)]).Should().Be(TimeSpan.FromMinutes(40));
        line.Together([Job("B", memory: 7), Job("C", memory: 7)]).Should().Be(TimeSpan.FromMinutes(80));
        line.Together([Job("B", memory: 25), Job("C", memory: 1)]).Should().Be(TimeSpan.FromMinutes(80));
        line.Together([Job("B", memory: 1, memoryExclusive: true), Job("C", share: 100)]).Should().Be(TimeSpan.FromMinutes(40));
    }

    private static GpuLine Line(double free, params Job[] jobs)
    {
        var line = new GpuLine();
        line.Measured(Memory(free));
        foreach (var (job, minute) in jobs.Select((j, i) => (j, i)))
        {
            line.Add(job with { AskedAt = Noon.AddMinutes(minute) }, Free);
        }

        return line;
    }

    private static PcMemory Memory(double free, params (Job Job, double Taken)[] jobs)
        => new() { Total = 32, Free = free, Taken = jobs.ToDictionary(j => j.Job.Id, j => j.Taken) };

    private static Job Running(string who, int share = 0, double memory = 0, bool memoryExclusive = false)
        => Job(who, share: share, memory: memory, memoryExclusive: memoryExclusive) with { StartedAt = Noon };

    private static Job Job(string who, RunMode mode = RunMode.Ask, int share = 0, double memory = 0, bool memoryExclusive = false) => new()
    {
        Id = JobId.Next(),
        Who = who,
        Why = "Test",
        Estimate = TimeSpan.FromMinutes(40),
        Share = share,
        Memory = memory,
        IsMemoryExclusive = memoryExclusive,
        Mode = mode,
        Command = "test",
        Folder = @"C:\work",
        AskedAt = Noon,
    };

    private static IEnumerable<string> Heard(IReadOnlyList<Decision> decisions) => decisions.Select(d => $"{d.Job.Who}: {d.Verdict}");
}
