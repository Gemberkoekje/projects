namespace GpuStick.Core.Test;

/// <summary>Short jobs that go ahead of longer ones. The PC in these tests has 32 GB; see <see cref="Line" />.</summary>
public sealed class GpuLine_short_jobs_specs
{
    private const bool Free = false;
    private const bool Blocked = true;

    private static readonly DateTimeOffset Noon = new(2026, 12, 29, 12, 00, 00, TimeSpan.FromHours(1));

    [Test]
    public void starts_a_short_test_before_the_long_ones_that_asked_earlier()
    {
        var a = Running("A", 15);
        var line = Line(a, Job("B", 15), Job("C", 15), Job("D", 15), Job("Quick", 1));

        // Not right away: a job that runs is never stopped.
        line.Decide(Free, Noon).Should().BeEmpty();
        Expected(line, Noon).Should().Equal("Quick 12:15", "B 12:16", "C 12:31", "D 12:46");

        line.Remove(a.Id);
        Heard(line.Decide(Free, Noon.AddMinutes(15))).Should().Equal("Quick: Go");
    }

    [Test]
    public void starts_the_shortest_one_first()
    {
        var line = Line(Job("Long", 15), Job("Short", 2), Job("Shorter", 1), Job("Just as short", 1));

        Expected(line, Noon).Should().Equal("Shorter 12:00", "Just as short 12:01", "Short 12:02", "Long 12:04");
        Heard(line.Decide(Free, Noon)).Should().Equal("Shorter: Go");
    }

    [TestCase(10, 5, "Second")]
    [TestCase(9, 5, "First")]
    [TestCase(2, 1, "Second")]
    [TestCase(1, 1, "First")]
    public void goes_ahead_only_of_a_job_that_takes_at_least_twice_as_long(int first, int second, string starts)
    {
        var line = Line(Job("First", first), Job("Second", second));

        Heard(line.Decide(Free, Noon)).Should().Equal($"{starts}: Go");
    }

    [Test]
    public void does_not_go_ahead_of_a_long_job_with_one_that_takes_more_than_five_minutes()
    {
        var line = Line(Job("Render", 120), Job("Test", 6));

        Heard(line.Decide(Free, Noon)).Should().Equal("Render: Go");
    }

    [Test]
    public void holds_a_long_job_up_for_five_minutes_and_no_longer()
    {
        var line = Line(Job("Long", 15));
        var started = new List<string>();

        // Every minute, a new test of a minute asks for its turn.
        for (var minute = 0; minute <= 5; minute++)
        {
            foreach (var done in line.Running.ToArray())
            {
                line.Remove(done.Id);
            }

            line.Add(Job("Quick", 1) with { AskedAt = Noon.AddMinutes(minute) }, Free);
            started.AddRange(Heard(line.Decide(Free, Noon.AddMinutes(minute))));
        }

        started.Should().Equal("Quick: Go", "Quick: Go", "Quick: Go", "Quick: Go", "Quick: Go", "Long: Go");
    }

    [Test]
    public void expects_a_long_job_to_be_held_up_for_five_minutes_and_no_longer()
    {
        var line = Line([Job("Long", 15), .. Enumerable.Range(1, 7).Select(i => Job($"Q{i}", 1))]);

        Expected(line, Noon).Should().Equal("Q1 12:00", "Q2 12:01", "Q3 12:02", "Q4 12:03", "Q5 12:04", "Long 12:05", "Q6 12:20", "Q7 12:21");
    }

    [Test]
    public void counts_the_time_that_a_short_job_really_took()
    {
        var line = Line(Job("Long", 15), Job("First", 4), Job("Second", 4));
        line.Decide(Free, Noon);
        line.Running.Should().ContainSingle().Which.Who.Should().Be("First");

        // It was done in a minute, so 4 minutes are left.
        line.Remove(line.Running[0].Id);
        Heard(line.Decide(Free, Noon.AddMinutes(1))).Should().Equal("Second: Go");
    }

    [Test]
    public void counts_the_time_that_a_short_job_runs_over()
    {
        var line = Line(Job("Long", 15), Job("First", 1), Job("Second", 1));
        line.Decide(Free, Noon);
        line.Running.Should().ContainSingle().Which.Who.Should().Be("First");

        line.Remove(line.Running[0].Id);
        Heard(line.Decide(Free, Noon.AddMinutes(4).AddSeconds(1))).Should().Equal("Long: Go");
    }

    [Test]
    public void counts_a_short_job_that_still_runs_over()
    {
        var line = Line(Running("Render", 60, share: 40), Job("Benchmark", 60), Job("First", 1, share: 10));
        Heard(line.Decide(Free, Noon)).Should().Equal("First: Go");

        // By now the first one has had 3 minutes, not 1.
        line.Add(Job("Second", 3, share: 10) with { AskedAt = Noon.AddMinutes(3) }, Free);
        line.Decide(Free, Noon.AddMinutes(3)).Should().BeEmpty();
    }

    [Test]
    public void counts_for_each_job_in_line_by_itself()
    {
        var line = Line(Job("Long", 15), Job("First", 4));
        line.Decide(Free, Noon);
        line.Add(Job("Later", 30) with { AskedAt = Noon.AddMinutes(2) }, Free);
        line.Add(Job("Second", 4) with { AskedAt = Noon.AddMinutes(3) }, Free);
        line.Remove(line.Running[0].Id);

        // Nobody passes Long any more. The second one may still go ahead of the job that came later.
        Heard(line.Decide(Free, Noon.AddMinutes(4))).Should().Equal("Long: Go");
        line.Remove(line.Running[0].Id);
        Heard(line.Decide(Free, Noon.AddMinutes(19))).Should().Equal("Second: Go");
    }

    [Test]
    public void does_not_go_ahead_of_a_job_that_the_user_lets_run()
    {
        var line = Line(Job("Long", 15), Job("Quick", 1));
        line.Let(line.Waiting[0].Id);

        Heard(line.Decide(Free, Noon)).Should().Equal("Long: Go");
    }

    [Test]
    public void does_not_go_ahead_of_a_job_with_the_users_ok_that_came_later()
    {
        var line = Line(Job("Quick", 1), Job("Agreed", 15, mode: RunMode.UserOk));

        Heard(line.Decide(Free, Noon)).Should().Equal("Agreed: Go");
    }

    [Test]
    public void holds_nobody_up_with_a_short_job_that_cannot_start_yet()
    {
        var line = Line(Running("Test", 40, share: 0, memory: 20), Job("Render", 40), Job("Quick", 1, share: 40, memory: 15));

        // The quick one has to wait for memory, and the render has all it needs.
        Heard(line.Decide(Free, Noon)).Should().Equal("Render: Go");
    }

    [TestCase(55, "Quick: Go")]
    [TestCase(56, "")]
    public void starts_a_short_job_next_to_a_running_one_if_it_fits(int share, string starts)
    {
        var line = Line(Running("Render", 60, share: 40), Job("Benchmark", 60), Job("Quick", 1, share: share));

        string.Concat(Heard(line.Decide(Free, Noon))).Should().Be(starts);
    }

    [Test]
    public void goes_ahead_of_a_longer_test_that_waits_for_memory()
    {
        var line = Line(Running("A", 40, share: 0, memory: 10), Job("Big", 40, share: 0, memory: 18), Job("Quick", 1, share: 0, memory: 2), Job("Small", 40, share: 0, memory: 2));

        Heard(line.Decide(Free, Noon)).Should().Equal("Quick: Go");
    }

    [Test]
    public void counts_a_short_test_that_goes_ahead_for_its_memory()
    {
        var line = Line(Running("A", 40, share: 0, memory: 10), Job("Big", 40, share: 0, memory: 18), Job("First", 4, share: 0, memory: 2), Job("Second", 4, share: 0, memory: 2));
        Heard(line.Decide(Free, Noon)).Should().Equal("First: Go");

        // The first one still runs, so it counts for the 4 minutes it said.
        line.Decide(Free, Noon.AddMinutes(1)).Should().BeEmpty();
    }

    [Test]
    public void does_not_count_a_test_that_wants_something_else()
    {
        var line = Line(Running("Render", 60), Job("Next render", 60), Job("Test", 60, share: 0, memory: 5), Job("Quick test", 4, share: 0, memory: 5), Job("Quick render", 4));
        Heard(line.Decide(Free, Noon)).Should().Equal("Quick test: Go", "Test: Go");

        line.Remove(line.Running[0].Id);
        Heard(line.Decide(Free, Noon.AddMinutes(30))).Should().Equal("Quick render: Go");
    }

    [Test]
    public void does_not_count_a_job_that_the_user_holds_up()
    {
        var line = Line(Job("Long", 15, mode: RunMode.Wait), Job("Quick", 5, mode: RunMode.Wait));
        line.Decide(Blocked, Noon).Should().BeEmpty();
        line.Decide(Blocked, Noon.AddMinutes(30)).Should().BeEmpty();

        Heard(line.Decide(Free, Noon.AddMinutes(60))).Should().Equal("Quick: Go");
    }

    [Test]
    public void shows_a_job_that_waits_for_the_users_memory_first()
    {
        var line = Line(Running("A", 15), Job("B", 15), Job("Short of memory", 15, share: 0, memory: 40), Job("Quick", 1));

        line.InOrder(Free, Noon).Select(w => w.Job.Who).Should().Equal("Short of memory", "Quick", "B");
    }

    private static GpuLine Line(params Job[] jobs)
    {
        var line = new GpuLine();
        line.Measured(new PcMemory { Total = 32, Free = 28, Taken = new Dictionary<JobId, double>() });
        foreach (var (job, second) in jobs.Select((j, i) => (j, i)))
        {
            line.Add(job with { AskedAt = Noon.AddSeconds(second) }, Free);
        }

        return line;
    }

    private static Job Running(string who, int minutes, int share = GpuLine.Everything, double memory = 0)
        => Job(who, minutes, share, memory) with { StartedAt = Noon };

    private static Job Job(string who, int minutes, int share = GpuLine.Everything, double memory = 0, RunMode mode = RunMode.Ask) => new()
    {
        Id = JobId.Next(),
        Who = who,
        Why = "Test",
        Estimate = TimeSpan.FromMinutes(minutes),
        Share = share,
        Memory = memory,
        Mode = mode,
        Command = who,
        Folder = @"C:\work",
        AskedAt = Noon,
    };

    private static IEnumerable<string> Heard(IReadOnlyList<Decision> decisions) => decisions.Select(d => $"{d.Job.Who}: {d.Verdict}");

    private static IEnumerable<string> Expected(GpuLine line, DateTimeOffset now)
        => line.InOrder(Free, now).Select(w => $"{w.Job.Who} {w.Start.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture)}");
}
