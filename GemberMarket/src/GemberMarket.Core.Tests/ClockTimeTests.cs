using GemberMarket.Core.Game;

namespace GemberMarket.Core.Tests;

public sealed class ClockTimeTests
{
    [Theory]
    [InlineData("00:00", 0)]
    [InlineData("07:30", 27000)]
    [InlineData("07:30:15", 27015)]
    [InlineData("23:59:59", 86399)]
    [InlineData("24:00", 86400)]
    public void ParsesTimesOfDay(string text, int seconds)
    {
        Assert.True(ClockTime.TryParse(text, out var time));
        Assert.Equal(seconds, time.Seconds);
    }

    [Theory]
    [InlineData("")]
    [InlineData("7:30")]
    [InlineData("07:60")]
    [InlineData("24:01")]
    [InlineData("25:00")]
    [InlineData("07:30:60")]
    [InlineData("07-30")]
    [InlineData("07:30:")]
    [InlineData("0７:30")]
    public void RejectsMalformedTimes(string text) => Assert.False(ClockTime.TryParse(text, out _));

    [Theory]
    [InlineData(27000, "07:30")]
    [InlineData(27015, "07:30:15")]
    [InlineData(86400, "24:00")]
    public void PrintsSecondsOnlyWhenThereAreAny(int seconds, string text) => Assert.Equal(text, new ClockTime(seconds).ToString());

    [Fact]
    public void AWindowIncludesItsStartButNotItsEnd()
    {
        var window = Window("07:00-11:00");

        Assert.False(window.WrapsMidnight);
        Assert.False(window.Contains(Seconds("06:59:59")));
        Assert.True(window.Contains(Seconds("07:00")));
        Assert.True(window.Contains(Seconds("10:59:59")));
        Assert.False(window.Contains(Seconds("11:00")));
    }

    [Fact]
    public void AWindowCanRunPastMidnight()
    {
        var window = Window("22:00-06:00");

        Assert.True(window.WrapsMidnight);
        Assert.True(window.Contains(Seconds("23:00")));
        Assert.True(window.Contains(Seconds("05:59")));
        Assert.False(window.Contains(Seconds("06:00")));
        Assert.False(window.Contains(Seconds("12:00")));
    }

    [Fact]
    public void TheWholeDayIsMidnightToMidnight()
    {
        var window = Window("00:00-24:00");

        Assert.True(window.Contains(0));
        Assert.True(window.Contains(ClockTime.SecondsPerDay - 1));
    }

    [Theory]
    [InlineData("07:00")]
    [InlineData("07:00-07:00")]
    [InlineData("24:00-06:00")]
    [InlineData("07:00 - 11:00")]
    [InlineData("07:00-11:61")]
    public void RejectsMalformedWindows(string text) => Assert.False(TimeWindow.TryParse(text, out _));

    private static TimeWindow Window(string text)
    {
        Assert.True(TimeWindow.TryParse(text, out var window));
        return window;
    }

    private static int Seconds(string text) => ClockTime.Parse(text).Seconds;
}
