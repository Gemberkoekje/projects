namespace GpuStick.Core.Test;

public sealed class SecondPcStatus_specs
{
    private static readonly DateTimeOffset Now = new(new DateTime(2026, 12, 30, 14, 20, 00, DateTimeKind.Local));
    private static readonly GpuSwitch Free = new() { IsOn = false, Since = Now.AddHours(-2) };
    private static readonly GpuSwitch Mine = new() { IsOn = true, Since = Now.AddMinutes(-15) };

    [Test]
    public void reads_the_memory()
    {
        var memory = SecondPcStatus.Read("17179869184 6442450944\r").Value;

        memory.Total.Should().Be(16);
        memory.Free.Should().Be(6);
        memory.Used.Should().Be(10);
    }

    [TestCase("")]
    [TestCase("16")]
    [TestCase("16 6 1")]
    [TestCase("0 0")]
    [TestCase("6 16")]
    [TestCase("16 -6")]
    [TestCase("16,5 6")]
    [TestCase("Access denied")]
    public void refuses_an_answer_about_something_else(string answer) => SecondPcStatus.Read(answer).IsValid.Should().BeFalse();

    [Test]
    public void says_that_it_is_still_looking() => SecondPcStatus.Unknown.Describe(Free, [], Now).Should().Be("Looking whether that PC is on.");

    [Test]
    public void says_that_it_is_on() => On().Describe(Free, [], Now).Should().Be("Off. Claude can run tests there.");

    [Test]
    public void says_since_when_the_user_has_it() => On().Describe(Mine, [], Now).Should().Be("On since 14:05. No tests there.");

    [Test]
    public void says_when_the_user_gets_it()
    {
        On().Describe(Mine, [Test("Vista", 6)], Now).Should().Be("On. Yours when Vista is done, ~14:26.");
        On().Describe(Mine, [Test("Vista", 6), Test("Kluskat", 9)], Now).Should().Be("On. Yours when the sessions are done, ~14:29.");
    }

    [Test]
    public void says_that_it_is_not_on_whatever_the_switch_says()
    {
        SecondPcStatus.Off.Describe(Free, [], Now).Should().Be("That PC isn't on. Tests run here.");
        SecondPcStatus.Off.Describe(Mine, [], Now).Should().Be("That PC isn't on. Tests run here.");
    }

    [Test]
    public void says_why_we_cannot_get_in() => SecondPcStatus.NoEntry("Some warning.\r\ntests@other-pc: Permission denied (publickey).\r\n\r\n").Describe(Free, [], Now)
        .Should().Be("That PC is on, but GPU Stick can't get in: tests@other-pc: Permission denied (publickey). Tests run here.");

    [Test]
    public void says_that_we_cannot_get_in_when_ssh_says_nothing() => SecondPcStatus.NoEntry(string.Empty).Describe(Free, [], Now)
        .Should().Be("That PC is on, but GPU Stick can't get in. Tests run here.");

    private static SecondPcStatus On() => SecondPcStatus.On(new PcMemory { Total = 16, Free = 6 });

    private static Job Test(string who, int minutes) => new()
    {
        Id = JobId.Next(),
        Who = who,
        Why = "Test",
        Estimate = TimeSpan.FromMinutes(minutes),
        Share = 0,
        Memory = 4,
        Mode = RunMode.Ask,
        Command = "test",
        Folder = @"C:\work",
        AskedAt = Now,
        StartedAt = Now,
        IsThere = true,
    };
}
