using System.Globalization;

namespace GpuStick.Core.Test;

/// <summary>
/// Tests that may run on the second PC. This PC has 8 GB free in these tests, and so has the second one, where everything takes
/// 1.5 times as long and half a minute more.
/// </summary>
public sealed class GpuLine_second_pc_specs
{
    private const bool Free = false;
    private const bool Blocked = true;

    private static readonly DateTimeOffset Noon = new(2026, 12, 30, 12, 00, 00, TimeSpan.FromHours(1));

    [Test]
    public void runs_a_test_here_when_there_is_room()
        => Heard(Line(Test("A")).Decide(Free, Noon)).Should().Equal("A: Go");

    [Test]
    public void sends_a_test_to_the_second_pc_when_it_is_done_sooner_there()
    {
        var line = Line(Test("A"), Test("B"));

        Heard(line.Decide(Free, Noon)).Should().Equal("A: Go", "B: GoThere");
        line.Running.Select(j => j.Who).Should().Equal("A");
        line.There.Select(j => j.Who).Should().Equal("B");
        line.Waiting.Should().BeEmpty();
    }

    [Test]
    public void counts_on_the_time_that_it_takes_there()
    {
        var line = Line(Test("A", minutes: 4), Test("B", minutes: 4));
        var there = line.Decide(Free, Noon)[1].Job;

        there.IsThere.Should().BeTrue();
        there.StartedAt.Should().Be(Noon);
        there.Estimate.Should().Be(TimeSpan.FromMinutes(6.5));
    }

    [Test]
    public void waits_for_this_pc_when_it_is_done_sooner_here()
    {
        // A is done in 1 minute, so B is done here in 11 minutes, and there in 15.5.
        var line = Line(Test("A", minutes: 1), Test("B", minutes: 10));

        Heard(line.Decide(Free, Noon)).Should().Equal("A: Go");
        Expected(line, Free, Noon).Should().Equal("B 12:01 here");
    }

    [Test]
    public void leaves_a_test_here_whose_session_does_not_say_that_it_may_run_there()
        => Heard(Line(Test("A"), Test("B") with { MayGoThere = false }).Decide(Free, Noon)).Should().Equal("A: Go");

    [Test]
    public void leaves_a_test_here_that_needs_more_memory_than_there_is_there()
    {
        var line = Line(Test("A"), Test("B", memory: 7));
        line.Measured(Second(free: 6));

        Heard(line.Decide(Free, Noon)).Should().Equal("A: Go");
        line.CanGoThere(line.Waiting[0]).Should().BeFalse();
    }

    [Test]
    public void sends_nothing_when_the_second_pc_is_off_or_in_use()
    {
        var line = Line(Test("A"), Test("B"));
        line.Measured(OtherPc.Closed);

        Heard(line.Decide(Free, Noon)).Should().Equal("A: Go");
    }

    [Test]
    public void runs_tests_side_by_side_there_as_far_as_they_fit()
    {
        var line = Line(Test("A"), Test("B", memory: 4), Test("C", memory: 4), Test("D", memory: 4));

        Heard(line.Decide(Free, Noon)).Should().Equal("A: Go", "B: GoThere", "C: GoThere");
        Expected(line, Free, Noon).Should().Equal("D 12:10 here");
    }

    [Test]
    public void counts_what_a_test_there_has_yet_to_take_but_not_twice()
    {
        var line = Line(Test("A", minutes: 60), Test("B", memory: 4), Test("C", memory: 4));
        line.Measured(Second(free: 7));
        var b = line.Decide(Free, Noon)[1].Job;

        // B has taken 1 GB, so 3 more is to come: there is no room for C.
        line.Measured(Second(free: 6, (b, 1)));
        line.Decide(Free, Noon).Should().BeEmpty();

        // Somebody closed a program there.
        line.Measured(Second(free: 7, (b, 1)));
        Heard(line.Decide(Free, Noon)).Should().Equal("C: GoThere");
    }

    [Test]
    public void waits_for_a_test_there_that_takes_longer_than_expected()
    {
        var line = Line(Blocked, Test("A", minutes: 4), Test("B"));
        Heard(line.Decide(Blocked, Noon)).Should().Equal("A: GoThere");

        // A should be done after 6.5 minutes.
        Heard(line.Decide(Blocked, Noon.AddMinutes(6.5))).Should().BeEmpty();
        Heard(line.Decide(Blocked, Noon.AddMinutes(9))).Should().BeEmpty();

        line.Remove(line.There[0].Id);
        Heard(line.Decide(Blocked, Noon.AddMinutes(10))).Should().Equal("B: GoThere");
    }

    [Test]
    public void keeps_room_there_for_the_first_one_in_line()
    {
        // B is there until 12:15:30. C would be done there at 12:31, and here at 12:40 after A.
        var line = Line(Test("A", minutes: 30), Test("B"), Test("C"), Test("D", memory: 3, minutes: 9));
        line.Measured(Second(free: 9));

        // There is room there for D, but then C may have to wait longer.
        Heard(line.Decide(Free, Noon)).Should().Equal("A: Go", "B: GoThere");
        Expected(line, Free, Noon).Should().Equal("C 12:15 there", "D 12:15 there");
    }

    [Test]
    public void starts_a_test_here_that_only_waited_for_one_that_goes_there()
    {
        // D fits next to A, but C asked first and doesn't. The second PC gets room for C when B is done.
        var line = Line(Test("A", minutes: 30), Test("B"), Test("C"), Test("D", memory: 2, minutes: 9));

        Heard(line.Decide(Free, Noon)).Should().Equal("A: Go", "B: GoThere");
        Expected(line, Free, Noon).Should().Equal("C 12:15 there", "D 12:15 here");

        line.Remove(line.There[0].Id);
        Heard(line.Decide(Free, Noon.AddMinutes(15.5))).Should().Equal("C: GoThere", "D: Go");
    }

    [Test]
    public void sends_tests_there_while_the_user_has_this_pc()
    {
        var line = Line(Blocked, Test("A"), Test("B"));

        // Only one fits there. The other one waits for that, and doesn't have to ask the user.
        Heard(line.Decide(Blocked, Noon)).Should().Equal("A: GoThere");
        Expected(line, Blocked, Noon).Should().Equal("B 12:15 there");
        line.CanGoThere(line.Waiting[0]).Should().BeTrue();
        line.Decide(Blocked, Noon.AddMinutes(5)).Should().BeEmpty();
    }

    [Test]
    public void asks_the_user_after_all_when_the_second_pc_goes_off()
    {
        var line = Line(Blocked, Test("A"), Test("B"));
        line.Decide(Blocked, Noon);
        line.Measured(OtherPc.Closed);

        Heard(line.Decide(Blocked, Noon.AddMinutes(5))).Should().Equal("B: Ask");
    }

    [Test]
    public void waits_for_a_moment_when_the_second_pc_does_not_answer()
    {
        var line = Line(Blocked, Test("A"));
        line.Measured(Second(free: 8) with { IsAnswering = false });
        line.Decide(Blocked, Noon).Should().BeEmpty();

        line.Measured(Second(free: 8));
        Heard(line.Decide(Blocked, Noon)).Should().Equal("A: GoThere");
    }

    [Test]
    public void lets_a_test_ask_right_away_when_the_second_pc_can_not_take_it()
    {
        var line = Line();
        line.Add(Test("A", memory: 9), Blocked).Should().Be(Verdict.Ask);
        line.Add(Test("B") with { MayGoThere = false }, Blocked).Should().Be(Verdict.Ask);
        line.Add(Test("C"), Blocked).Should().Be(Verdict.Wait);
    }

    [Test]
    public void sends_a_test_there_when_the_programs_of_the_user_have_the_memory_here()
    {
        var line = Line(Test("A"));
        line.Measured(Memory(free: 3));

        Heard(line.Decide(Free, Noon)).Should().Equal("A: GoThere");
    }

    [Test]
    public void does_not_ask_the_user_for_memory_while_a_test_waits_for_the_second_pc()
    {
        var line = Line(Test("A"), Test("B"));
        line.Measured(Memory(free: 3));

        Heard(line.Decide(Free, Noon)).Should().Equal("A: GoThere");
        line.Decide(Free, Noon.AddMinutes(12)).Should().BeEmpty();
    }

    [Test]
    public void knows_a_test_there_again_after_a_restart()
    {
        var line = Line();
        line.Add(Test("A") with { StartedAt = Noon, IsThere = true }, Free);

        line.There.Select(j => j.Who).Should().Equal("A");
        line.Running.Should().BeEmpty();
        line.MemoryRoom().Should().Be(8);
        line.Remove(line.There[0].Id);
        line.There.Should().BeEmpty();
    }

    [Test]
    public void gives_a_test_that_comes_back_its_old_place()
    {
        var line = Line(Test("A"), Test("B"), Test("C", minutes: 30));
        var b = line.Decide(Free, Noon)[1].Job;
        line.Measured(OtherPc.Closed);

        line.Remove(b.Id);
        line.Add(b with { StartedAt = DateTimeOffset.MinValue, IsThere = false, MayGoThere = false }, Free);

        line.Waiting.Select(j => j.Who).Should().Equal("B", "C");
    }

    private static GpuLine Line(params Job[] jobs) => Line(Free, jobs);

    private static GpuLine Line(bool blocked, params Job[] jobs)
    {
        var line = new GpuLine();
        line.Measured(Memory(free: 8));
        line.Measured(Second(free: 8));
        foreach (var (job, second) in jobs.Select((j, i) => (j, i)))
        {
            line.Add(job with { AskedAt = Noon.AddSeconds(second - 60) }, blocked);
        }

        return line;
    }

    private static PcMemory Memory(double free) => new() { Total = 32, Free = free };

    private static OtherPc Second(double free, params (Job Job, double Taken)[] jobs) => new()
    {
        IsOpen = true,
        Memory = new PcMemory { Total = 16, Free = free, Taken = jobs.ToDictionary(j => j.Job.Id, j => j.Taken) },
        TimesAsLong = 1.5,
    };

    private static Job Test(string who, double memory = 6, int minutes = 10) => new()
    {
        Id = JobId.Next(),
        Who = who,
        Why = "Test",
        Estimate = TimeSpan.FromMinutes(minutes),
        Share = 0,
        Memory = memory,
        MayGoThere = true,
        Mode = RunMode.Ask,
        Command = "test",
        Folder = @"C:\work",
        AskedAt = Noon,
    };

    private static IEnumerable<string> Heard(IReadOnlyList<Decision> decisions) => decisions.Select(d => $"{d.Job.Who}: {d.Verdict}");

    private static IEnumerable<string> Expected(GpuLine line, bool blocked, DateTimeOffset now)
        => line.InOrder(blocked, now).Select(e => $"{e.Job.Who} {e.Start.ToString("HH:mm", CultureInfo.InvariantCulture)} {(e.IsThere ? "there" : "here")}");
}
