namespace GpuStick.Core.Test;

public sealed class Words_specs
{
    private static readonly DateTimeOffset Now = At(30, 14, 20);

    [Test]
    public void a_moment_today_is_a_time() => Words.Moment(At(30, 0, 5), Now).Should().Be("00:05");

    [Test]
    public void a_moment_yesterday_says_so() => Words.Moment(At(29, 23, 55), Now).Should().Be("yesterday 23:55");

    [Test]
    public void an_earlier_moment_has_a_date() => Words.Moment(At(4, 9, 0), Now).Should().Be("4 Dec 09:00");

    private static DateTimeOffset At(int day, int hour, int minute) => new(new DateTime(2026, 12, day, hour, minute, 00, DateTimeKind.Local));
}
