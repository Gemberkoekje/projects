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
            Session = new SessionId("94eb7e40"),
            Why = "Two\nlines, \"quotes\" and é",
            Estimate = TimeSpan.FromMinutes(40),
            Share = 40,
            Memory = 2.5,
            IsMemoryExclusive = true,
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

    [TestCase(6.97, "6.9 GB")]
    [TestCase(7, "7 GB")]
    [TestCase(0.05, "0 GB")]
    public void never_writes_more_room_than_there_is(double free, string expected) => Words.Room(free).Should().Be(expected);

    [TestCase(40, 0, false, "40%")]
    [TestCase(100, 0, false, "GPU exclusive")]
    [TestCase(100, 6, false, "GPU exclusive, 6 GB")]
    [TestCase(40, 6, false, "40%, 6 GB")]
    [TestCase(40, 6, true, "40%, memory exclusive")]
    [TestCase(0, 2.5, false, "2.5 GB memory")]
    [TestCase(0, 6, true, "memory exclusive")]
    [TestCase(100, 6, true, "both exclusive")]
    public void writes_what_a_job_takes(int share, double memory, bool alone, string expected) => Words.Share(new Job
    {
        Id = JobId.Next(),
        Who = "Vista",
        Why = "Test",
        Estimate = TimeSpan.FromMinutes(1),
        Share = share,
        Memory = memory,
        IsMemoryExclusive = alone,
        Mode = RunMode.Ask,
        Command = "x",
        Folder = @"C:\work",
        AskedAt = DateTimeOffset.UnixEpoch,
    }).Should().Be(expected);

    [TestCase(0.2, "1 min")]
    [TestCase(20, "20 min")]
    [TestCase(60, "1 h")]
    [TestCase(89.5, "1 h 30 min")]
    public void writes_a_duration(double minutes, string expected) => Words.Span(TimeSpan.FromMinutes(minutes)).Should().Be(expected);
}
