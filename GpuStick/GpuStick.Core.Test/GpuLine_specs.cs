namespace GpuStick.Core.Test;

public sealed class GpuLine_specs
{
    private const bool Free = false;
    private const bool Blocked = true;

    private static readonly DateTimeOffset Noon = new(2026, 12, 26, 12, 00, 00, TimeSpan.FromHours(1));

    [Test]
    public void starts_a_job_when_nobody_has_the_gpu()
    {
        var line = new GpuLine();
        var vista = Job("Vista");

        line.Add(vista, Free).Should().Be(Verdict.Wait);
        Heard(line.Decide(Free, Noon)).Should().Equal("Vista: Go");

        line.Running.Should().Equal(vista with { StartedAt = Noon });
        line.Waiting.Should().BeEmpty();
    }

    [Test]
    public void lets_one_job_run_at_a_time_in_the_order_they_asked()
    {
        var line = Running("Vista");
        line.Add(Job("Third", minute: 2), Free);
        line.Add(Job("Second", minute: 1), Free);

        line.Decide(Free, Noon).Should().BeEmpty();

        line.Remove(line.Running[0].Id);
        Heard(line.Decide(Free, Noon)).Should().Equal("Second: Go");
        line.Waiting.Should().ContainSingle().Which.Who.Should().Be("Third");
    }

    [Test]
    public void tells_a_new_job_to_ask_when_the_user_has_the_gpu()
    {
        var line = new GpuLine();

        line.Add(Job("Vista"), Blocked).Should().Be(Verdict.Ask);

        line.Waiting.Should().BeEmpty();
    }

    [Test]
    public void does_not_stop_a_running_job_when_the_switch_goes_on()
    {
        var line = Running("Vista");

        line.Decide(Blocked, Noon).Should().BeEmpty();

        line.Running.Should().ContainSingle();
    }

    [Test]
    public void tells_a_job_in_line_to_ask_only_when_its_turn_comes()
    {
        var line = Running("Vista");
        line.Add(Job("GemberFit"), Free);

        line.Decide(Blocked, Noon).Should().BeEmpty();

        line.Remove(line.Running[0].Id);
        Heard(line.Decide(Blocked, Noon)).Should().Equal("GemberFit: Ask");
        line.Waiting.Should().BeEmpty();
    }

    [Test]
    public void keeps_a_job_that_asked_the_user_in_line_until_the_switch_goes_off()
    {
        var line = new GpuLine();
        line.Add(Job("Vista", RunMode.Wait), Blocked).Should().Be(Verdict.Wait);

        line.Decide(Blocked, Noon).Should().BeEmpty();
        Heard(line.Decide(Free, Noon)).Should().Equal("Vista: Go");
    }

    [Test]
    public void starts_the_job_the_user_lets_run_before_the_others()
    {
        var line = new GpuLine();
        line.Add(Job("First", RunMode.Wait), Blocked);
        var second = Job("Second", RunMode.Wait, minute: 1);
        line.Add(second, Blocked);

        line.Let(second.Id);

        Heard(line.Decide(Blocked, Noon)).Should().Equal("Second: Go");
        line.Decide(Blocked, Noon).Should().BeEmpty();
    }

    [Test]
    public void runs_every_job_the_user_lets_run_one_after_the_other()
    {
        var line = new GpuLine();
        Job[] jobs = [Job("Other", RunMode.Wait), Job("First", RunMode.Wait, minute: 1), Job("Second", RunMode.Wait, minute: 2)];
        Array.ForEach(jobs, j => line.Add(j, Blocked));

        line.Let(jobs[1].Id);
        line.Let(jobs[2].Id);

        Heard(line.Decide(Blocked, Noon)).Should().Equal("First: Go");
        line.Remove(jobs[1].Id);
        Heard(line.Decide(Blocked, Noon)).Should().Equal("Second: Go");
        line.Remove(jobs[2].Id);
        line.Decide(Blocked, Noon).Should().BeEmpty();
        line.Waiting.Should().ContainSingle().Which.Who.Should().Be("Other");
    }

    [Test]
    public void expects_the_jobs_the_user_lets_run_before_the_others()
    {
        var line = Running("Vista");
        line.Add(Job("Other", RunMode.Wait, minute: 1), Blocked);
        var second = Job("Second", RunMode.Wait, minute: 2);
        line.Add(second, Blocked);

        line.Let(second.Id);

        // In the order of Waiting: Other after Second, which starts when Vista is done.
        line.ExpectedStarts(Noon).Should().Equal(Noon.AddMinutes(80), Noon.AddMinutes(40));
    }

    [Test]
    public void asks_again_for_the_jobs_that_have_not_started()
    {
        var line = new GpuLine();
        Job[] jobs = [Job("First", RunMode.Wait), Job("Second", RunMode.Wait, minute: 1), Job("Agreed in the chat", RunMode.UserOk, minute: 2)];
        Array.ForEach(jobs, j => line.Add(j, Blocked));
        line.Let(jobs[0].Id);
        line.Let(jobs[1].Id);
        line.Decide(Blocked, Noon);

        line.AskAgain();

        line.Running.Should().ContainSingle().Which.Who.Should().Be("First");
        line.Remove(jobs[0].Id);
        Heard(line.Decide(Blocked, Noon)).Should().Equal("Agreed in the chat: Go");
        line.Waiting.Should().ContainSingle().Which.Who.Should().Be("Second");
    }

    [Test]
    public void starts_a_job_with_the_users_ok_while_the_switch_is_on()
    {
        var line = new GpuLine();
        line.Add(Job("Vista", RunMode.UserOk), Blocked);

        Heard(line.Decide(Blocked, Noon)).Should().Equal("Vista: Go");
    }

    [Test]
    public void never_lets_the_users_ok_push_another_session_aside()
    {
        var line = Running("Vista");
        line.Add(Job("GemberFit", RunMode.UserOk), Free);

        line.Decide(Free, Noon).Should().BeEmpty();
    }

    [Test]
    public void replaces_the_waiting_job_when_the_same_work_comes_back_with_an_ok()
    {
        var line = new GpuLine();
        line.Add(Job("Vista", RunMode.Wait), Blocked);
        line.Add(Job("Vista", RunMode.UserOk, minute: 5), Blocked);

        Heard(line.Decide(Blocked, Noon)).Should().Equal("Vista: Replaced", "Vista: Go");
    }

    [Test]
    public void takes_back_a_running_job_after_a_restart_of_the_app()
    {
        var line = new GpuLine();
        line.Add(Job("GemberFit"), Free);
        line.Add(Job("Vista") with { StartedAt = Noon.AddMinutes(-10) }, Blocked).Should().Be(Verdict.Wait);

        line.Decide(Free, Noon).Should().BeEmpty();
        line.Running.Should().ContainSingle().Which.Who.Should().Be("Vista");
    }

    [Test]
    public void adds_up_the_estimates_to_tell_when_a_job_can_start()
    {
        var line = Running("Vista");
        line.Add(Job("Second", minute: 1), Free);
        line.Add(Job("Third", minute: 2), Free);

        line.ExpectedStarts(Noon.AddMinutes(15)).Should().Equal(Noon.AddMinutes(40), Noon.AddMinutes(80));
    }

    [Test]
    public void expects_a_job_past_its_estimate_to_end_any_moment()
    {
        var line = Running("Vista");
        line.Add(Job("Second", minute: 1), Free);

        line.ExpectedStarts(Noon.AddMinutes(55)).Should().Equal(Noon.AddMinutes(55));
    }

    [Test]
    public void runs_jobs_side_by_side_up_to_95_percent()
    {
        var line = new GpuLine();
        line.Add(Job("A", share: 40), Free);
        line.Add(Job("B", minute: 1, share: 55), Free);
        line.Add(Job("C", minute: 2, share: 1), Free);

        Heard(line.Decide(Free, Noon)).Should().Equal("A: Go", "B: Go");
        line.Room().Should().Be(0);
    }

    [Test]
    public void starts_an_exclusive_job_only_when_the_gpu_is_empty_and_then_keeps_everyone_out()
    {
        var line = Running("A", share: 10);
        line.Add(Job("Performance test"), Free);
        line.Decide(Free, Noon).Should().BeEmpty();

        line.Remove(line.Running[0].Id);
        Heard(line.Decide(Free, Noon)).Should().Equal("Performance test: Go");

        line.Add(Job("B", minute: 1, share: 1), Free);
        line.Decide(Free, Noon).Should().BeEmpty();
    }

    [Test]
    public void lets_nobody_overtake_a_job_that_waits_for_room()
    {
        var line = Running("A", share: 50);
        line.Add(Job("Big", share: 80), Free);
        line.Add(Job("Small", minute: 1, share: 5), Free);

        line.Decide(Free, Noon).Should().BeEmpty();
        line.Room().Should().Be(0);
    }

    [Test]
    public void does_not_let_a_new_job_join_running_ones_when_the_switch_is_on()
    {
        var line = Running("A", share: 50);
        line.Add(Job("B", RunMode.Wait, share: 20), Blocked);
        line.Decide(Blocked, Noon).Should().BeEmpty();

        line.Let(line.Waiting[0].Id);
        Heard(line.Decide(Blocked, Noon)).Should().Equal("B: Go");
    }

    [Test]
    public void tells_whether_a_waiting_job_fits_next_to_the_running_ones()
    {
        var line = Running("A", share: 40);
        line.HasRoomFor(Job("B", share: 55)).Should().BeTrue();
        line.HasRoomFor(Job("C", share: 56)).Should().BeFalse();
        line.HasRoomFor(Job("Performance test")).Should().BeFalse();
    }

    [Test]
    public void tells_how_much_room_there_is()
    {
        new GpuLine().Room().Should().Be(GpuLine.Everything);
        Running("A", share: 40).Room().Should().Be(55);
        Running("A").Room().Should().Be(0);
    }

    [Test]
    public void expects_a_job_to_start_as_soon_as_enough_others_are_done()
    {
        var line = Running("A", share: 60);
        line.Add(Job("B", minute: 1, share: 30) with { Estimate = TimeSpan.FromMinutes(100) }, Free);
        line.Decide(Free, Noon);
        line.Add(Job("C", minute: 2, share: 60), Free);
        line.Add(Job("Performance test", minute: 3), Free);

        // C starts when A is done at 12:40; the test when B is done at 13:40.
        line.ExpectedStarts(Noon.AddMinutes(10)).Should().Equal(Noon.AddMinutes(40), Noon.AddMinutes(100));
    }

    [Test]
    public void tells_how_long_jobs_take_together()
    {
        new GpuLine().Together([Job("A"), Job("B"), Job("C")]).Should().Be(TimeSpan.FromMinutes(120));
        new GpuLine().Together([Job("A", share: 40), Job("B", share: 40), Job("C", share: 40)]).Should().Be(TimeSpan.FromMinutes(80));
        new GpuLine().Together([Job("A", share: 40) with { Estimate = TimeSpan.FromMinutes(90) }, Job("B", share: 40)]).Should().Be(TimeSpan.FromMinutes(90));
    }

    private static GpuLine Running(string who, int share = GpuLine.Everything)
    {
        var line = new GpuLine();
        line.Add(Job(who, share: share) with { StartedAt = Noon }, Free);
        return line;
    }

    private static Job Job(string who, RunMode mode = RunMode.Ask, int minute = 0, int share = GpuLine.Everything) => new()
    {
        Id = JobId.Next(),
        Who = who,
        Why = "Test",
        Estimate = TimeSpan.FromMinutes(40),
        Share = share,
        Mode = mode,
        Command = "render",
        Folder = @"C:\work",
        AskedAt = Noon.AddMinutes(minute),
    };

    private static IEnumerable<string> Heard(IReadOnlyList<Decision> decisions) => decisions.Select(d => $"{d.Job.Who}: {d.Verdict}");
}
