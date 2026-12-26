namespace GpuStick.Core.Test;

public sealed class Messages_specs
{
    [Test]
    public void a_job_survives_the_trip()
    {
        var job = new Job
        {
            Id = JobId.Next(),
            Who = "Vista",
            Why = "Two\nlines, \"quotes\" and é",
            Estimate = TimeSpan.FromMinutes(40),
            Share = 40,
            Mode = RunMode.Wait,
            Command = "dotnet x",
            Folder = @"C:\git",
            AskedAt = DateTimeOffset.UnixEpoch,
        };
        var line = new ClientMessage { Kind = ClientMessageKind.Run, Job = job }.ToLine();

        line.Should().NotContain("\n");
        ClientMessage.FromLine(line).Job.Should().Be(job);
    }

    [TestCase("")]
    [TestCase("hello")]
    [TestCase("null")]
    public void nonsense_is_no_message(string line) => ClientMessage.FromLine(line).Kind.Should().Be(ClientMessageKind.None);

    [TestCase(0.2, "1 min")]
    [TestCase(20, "20 min")]
    [TestCase(60, "1 h")]
    [TestCase(89.5, "1 h 30 min")]
    public void writes_a_duration(double minutes, string expected) => Words.Span(TimeSpan.FromMinutes(minutes)).Should().Be(expected);
}
