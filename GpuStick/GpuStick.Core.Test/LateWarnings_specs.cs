namespace GpuStick.Core.Test;

public sealed class LateWarnings_specs
{
    private static readonly DateTimeOffset Noon = new(2026, 12, 28, 12, 00, 00, TimeSpan.Zero);

    [TestCase(1, 11)]
    [TestCase(3, 13)]
    [TestCase(20, 30)]
    [TestCase(40, 60)]
    [TestCase(120, 180)]
    public void warns_at_half_as_long_again_and_10_minutes_over(int estimate, int late)
    {
        var job = Job(estimate);

        new LateWarnings().IsDue(job, Noon.AddMinutes(late).AddSeconds(-1)).Should().BeFalse();
        new LateWarnings().IsDue(job, Noon.AddMinutes(late)).Should().BeTrue();
    }

    [Test]
    public void does_not_warn_about_a_job_that_waits()
        => new LateWarnings().IsDue(Job(3) with { StartedAt = DateTimeOffset.MinValue }, Noon.AddDays(1)).Should().BeFalse();

    [Test]
    public void warns_again_when_the_job_has_run_twice_as_long()
    {
        var warnings = new LateWarnings();
        var job = Job(3);
        warnings.Warn(job, Noon.AddMinutes(14));

        warnings.IsDue(job, Noon.AddMinutes(27)).Should().BeFalse();
        warnings.IsDue(job, Noon.AddMinutes(28)).Should().BeTrue();
    }

    [Test]
    public void remembers_only_jobs_that_run()
    {
        var warnings = new LateWarnings();
        var (job, gone) = (Job(3), Job(3));
        warnings.Warn(job, Noon.AddMinutes(14));
        warnings.Warn(gone, Noon.AddMinutes(14));

        warnings.Keep([job]);

        warnings.IsDue(job, Noon.AddMinutes(15)).Should().BeFalse();
        warnings.IsDue(gone, Noon.AddMinutes(15)).Should().BeTrue();
    }

    [Test]
    public void says_what_is_late_and_when_it_warns_again()
        => new LateWarnings().Warn(Job(3), Noon.AddMinutes(14).AddSeconds(20)).Should()
            .StartWith("\"Battle test\" should take 3 min, but has run for 14 min, since ").And
            .Contain($"If it still runs at {Words.Clock(Noon.AddMinutes(28).AddSeconds(40))}, you hear this again.").And
            .EndWith("Its command: battle.exe");

    [Test]
    public void cuts_a_long_command()
        => new LateWarnings().Warn(Job(3) with { Command = new string('x', 500) }, Noon.AddMinutes(14)).Should().EndWith($" {new string('x', 160)}...");

    private static Job Job(int minutes) => new()
    {
        Id = JobId.Next(),
        Who = "Vista",
        Why = "Battle test",
        Estimate = TimeSpan.FromMinutes(minutes),
        Share = GpuLine.Everything,
        Mode = RunMode.Ask,
        Command = "battle.exe",
        Folder = @"C:\work",
        AskedAt = Noon,
        StartedAt = Noon,
    };
}
