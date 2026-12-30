using Qowaiv.Validation.Abstractions;

namespace GpuStick.Core.Test;

public sealed class RunRequest_specs
{
    [Test]
    public void reads_all_options_and_leaves_the_command_alone()
    {
        var request = RunRequest.Parse(["--who", "Vista", "--why", "Reference render", "--for", "40m", "--share", "30", "--", "dotnet", "Vista.App.dll", "--wait", "--", "x"]).Value;

        request.Should().BeEquivalentTo(new RunRequest
        {
            Who = "Vista",
            Why = "Reference render",
            Estimate = TimeSpan.FromMinutes(40),
            Share = 30,
            Memory = 0,
            IsMemoryExclusive = false,
            Mode = RunMode.Ask,
            Command = ["dotnet", "Vista.App.dll", "--wait", "--", "x"],
        });
    }

    [Test]
    public void reads_what_goes_along_to_the_second_pc()
    {
        var request = Parse("--share", "0", "--memory", "5", "--anywhere", "--with", @"C:\a.gradle", "--with", "packs", "--env", "THROW_DIR").Value;

        request.IsAnywhere.Should().BeTrue();
        request.With.Should().Equal(@"C:\a.gradle", "packs");
        request.Variables.Should().Equal("THROW_DIR");
    }

    [TestCase("--anywhere")]
    [TestCase("--share", "0", "--anywhere")]
    [TestCase("--share", "10", "--memory", "5", "--anywhere")]
    [TestCase("--share", "0", "--share", "10", "--memory", "5", "--anywhere")]
    [TestCase("--memory", "5", "--anywhere")]
    [TestCase("--share", "0", "--memory", "5", "--exclusive", "memory", "--anywhere")]
    [TestCase("--share", "0", "--memory", "5", "--with", "x")]
    [TestCase("--share", "0", "--memory", "5", "--env", "X")]
    [TestCase("--share", "0", "--memory", "5", "--anywhere", "--with")]
    [TestCase("--share", "0", "--memory", "5", "--anywhere", "--env")]
    public void only_sends_a_test_without_gpu_work_there(params string[] options) => Parse(options).IsValid.Should().BeFalse();

    [TestCase("--wait", RunMode.Wait)]
    [TestCase("--user-ok", RunMode.UserOk)]
    public void reads_the_mode(string option, RunMode expected)
        => RunRequest.Parse(["--who", "V", "--why", "R", "--for", "1h", option, "--", "x"]).Value.Mode.Should().Be(expected);

    [TestCase("40", 40)]
    [TestCase("40m", 40)]
    [TestCase("40min", 40)]
    [TestCase("2h", 120)]
    [TestCase("1h30m", 90)]
    [TestCase("1H30", 90)]
    public void reads_the_time(string text, int minutes)
        => RunRequest.Parse(["--who", "V", "--why", "R", "--for", text, "--", "x"]).Value.Estimate.Should().Be(TimeSpan.FromMinutes(minutes));

    [Test]
    public void has_the_gpu_to_itself_unless_it_says_otherwise()
        => RunRequest.Parse(["--who", "V", "--why", "R", "--for", "1h", "--", "x"]).Value.Share.Should().Be(GpuLine.Everything);

    [TestCase("1", true)]
    [TestCase("95%", true)]
    [TestCase("96", false)]
    [TestCase("100", false)]
    [TestCase("0", false)]
    [TestCase("-1", false)]
    [TestCase("half", false)]
    public void takes_a_share_up_to_95(string share, bool ok)
        => RunRequest.Parse(["--who", "V", "--why", "R", "--for", "1h", "--share", share, "--", "x"]).IsValid.Should().Be(ok);

    [TestCase("5", 5)]
    [TestCase("2.5", 2.5)]
    [TestCase("5g", 5)]
    [TestCase("12GB", 12)]
    [TestCase("12 GB", 12)]
    public void reads_the_memory_and_no_gpu(string text, double gigabytes)
    {
        var request = Parse("--share", "0", "--memory", text).Value;

        request.Memory.Should().Be(gigabytes);
        request.Share.Should().Be(0);
        request.IsMemoryExclusive.Should().BeFalse();
    }

    [TestCase("")]
    [TestCase("0")]
    [TestCase("-5")]
    [TestCase("2,5")]
    [TestCase("512m")]
    [TestCase("a lot")]
    public void refuses_what_is_not_an_amount_of_memory(string text) => Parse("--share", "0", "--memory", text).IsValid.Should().BeFalse();

    [Test]
    public void does_not_take_a_next_option_for_the_memory() => Parse("--memory", "--wait").IsValid.Should().BeFalse();

    [TestCase(new[] { "--exclusive", "gpu" }, GpuLine.Everything, false)]
    [TestCase(new[] { "--exclusive", "gpu", "--memory", "4" }, GpuLine.Everything, false)]
    [TestCase(new[] { "--exclusive", "memory", "--share", "0" }, 0, true)]
    [TestCase(new[] { "--exclusive", "memory", "--share", "40", "--memory", "4" }, 40, true)]
    [TestCase(new[] { "--exclusive", "both" }, GpuLine.Everything, true)]
    [TestCase(new[] { "--exclusive", "Both", "--memory", "4" }, GpuLine.Everything, true)]
    [TestCase(new[] { "--memory", "4" }, GpuLine.Everything, false)]
    public void has_the_gpu_or_the_memory_or_both_to_itself(string[] options, int share, bool memory)
    {
        var request = Parse(options).Value;

        request.Share.Should().Be(share);
        request.IsMemoryExclusive.Should().Be(memory);
    }

    [TestCase(new[] { "--exclusive", "gpu", "--share", "40" }, "--share lets others use the GPU too")]
    [TestCase(new[] { "--exclusive", "both", "--share", "0" }, "--share lets others use the GPU too")]
    [TestCase(new[] { "--exclusive", "memory" }, "With --exclusive memory, say with --share")]
    [TestCase(new[] { "--exclusive", "all" }, "--exclusive must be gpu, memory or both")]
    [TestCase(new[] { "--exclusive" }, "--exclusive must be gpu, memory or both")]
    public void explains_what_is_wrong_with_exclusive(string[] options, string problem)
        => Parse(options).Messages.Should().ContainSingle().Which.Message.Should().StartWith(problem);

    [TestCase("")]
    [TestCase("0")]
    [TestCase("soon")]
    [TestCase("-5")]
    public void refuses_what_is_not_a_time(string text)
        => RunRequest.Parse(["--who", "V", "--why", "R", "--for", text, "--", "x"]).IsValid.Should().BeFalse();

    [Test]
    public void says_everything_that_is_missing() => RunRequest.Parse([]).Messages.Should().HaveCount(4);

    [Test]
    public void does_not_take_the_command_for_a_value()
        => RunRequest.Parse(["--why", "R", "--for", "1h", "--who", "--", "dotnet"]).Messages.Should().ContainSingle().Which.Message.Should().StartWith("--who");

    [Test]
    public void refuses_two_modes() => RunRequest.Parse(["--who", "V", "--why", "R", "--for", "1h", "--wait", "--user-ok", "--", "x"]).IsValid.Should().BeFalse();

    [Test]
    public void refuses_a_command_without_dashes() => RunRequest.Parse(["--who", "V", "--why", "R", "--for", "1h", "dotnet"]).IsValid.Should().BeFalse();

    private static Result<RunRequest> Parse(params string[] options) => RunRequest.Parse(["--who", "V", "--why", "R", "--for", "1h", .. options, "--", "x"]);
}
