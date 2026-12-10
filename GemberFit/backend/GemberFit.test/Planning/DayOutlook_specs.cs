using static GemberFit.test.TestHelpers.ModelFixtures;
using static GemberFit.test.TestHelpers.PlanFixtures;
using static GemberFit.test.TestHelpers.WeatherFixtures;

namespace GemberFit.test.Planning;

public sealed class DayOutlook_specs
{
    private static readonly DateTimeOffset Early = At(Monday, 7);

    private static DayOutlook Outlook(IEnumerable<ForecastHour> hours, DateTimeOffset now, int walk = 20)
        => DayOutlook.Of(Monday, Fetched(now, hours), now, walk, Zone, Numbers);

    [Test]
    public void a_day_dry_from_8_to_20_is_dry_all_day()
    {
        Outlook(Day(Monday, 6), Early).Should().BeEquivalentTo(new { Weather = DayWeather.Dry, Walkable = true, Line = "Droog de hele dag · 6°C" });
    }

    [Test]
    public void rain_before_8_and_after_20_doesn_t_count()
    {
        Outlook(Day(Monday, 6, (0, 8), (20, 24)), Early).Line.Should().Be("Droog de hele dag · 6°C");
    }

    [Test]
    public void a_day_without_a_dry_hour_is_rain_all_day()
    {
        Outlook(Wet(Monday, 9), Early).Should().BeEquivalentTo(new { Weather = DayWeather.Wet, Walkable = false, Line = "Regen de hele dag · 9°C" });
    }

    [Test]
    public void a_dry_stretch_the_walk_fits_in_is_named_by_its_hours()
    {
        Outlook(Day(Monday, 7, (8, 12), (16, 20)), Early).Should().BeEquivalentTo(new
        {
            Weather = DayWeather.Dry,
            Walkable = true,
            Line = "Droog van 12:00 tot 16:00 · 7°C",
        });
    }

    [TestCase(0.1, 10, DayWeather.Wet)]
    [TestCase(0, 40, DayWeather.Wet)]
    [TestCase(0.09, 39, DayWeather.Dry)]
    public void an_hour_is_dry_with_under_0_1_mm_and_a_chance_under_40_percent(double millimetres, int chance, DayWeather weather)
    {
        var hours = Day(Monday, 6).Select(hour => hour with { RainMillimetres = millimetres, RainChance = chance });

        Outlook(hours, Early).Weather.Should().Be(weather);
    }

    [Test]
    public void today_a_dry_stretch_that_is_over_no_longer_fits_the_walk()
    {
        var outlook = Outlook(Day(Monday, 7, (11, 20)), At(Monday, 17));

        outlook.Should().BeEquivalentTo(new { Weather = DayWeather.Dry, Walkable = false, Line = "Regen vanaf 11:00 · 7°C" });
    }

    [TestCase(30, true, "Droog van 12:00 tot 16:00 · 7°C")]
    [TestCase(50, false, "Regen vanaf 16:00 · 7°C")]
    public void today_the_walk_must_fit_in_what_is_left_of_the_stretch(int minute, bool walkable, string line)
    {
        var outlook = Outlook(Day(Monday, 7, (8, 12), (16, 20)), At(Monday, 15, minute));

        outlook.Should().BeEquivalentTo(new { Walkable = walkable, Line = line });
    }

    [Test]
    public void late_on_a_day_that_turned_dry_it_is_dry_until_20()
    {
        Outlook(Day(Monday, 7, (8, 12)), At(Monday, 19, 50)).Should().BeEquivalentTo(new { Walkable = false, Line = "Droog tot 20:00 · 7°C" });
    }

    [Test]
    public void an_hour_the_forecast_lacks_counts_as_wet()
    {
        var hours = Day(Monday, 6).Where(hour => hour.Start != At(Monday, 12));

        Outlook(hours, Early, walk: 60).Should().BeEquivalentTo(new { Weather = DayWeather.Dry, Line = "Droog van 08:00 tot 12:00 · 6°C" });
    }

    [Test]
    public void a_day_the_forecast_doesn_t_cover_has_no_line()
    {
        Outlook(Day(Monday.AddDays(1), 6), Early).Should().BeEquivalentTo(new { Weather = DayWeather.None, Walkable = false, Line = string.Empty });
    }

    [TestCase(5.5, "6°C")]
    [TestCase(-0.4, "0°C")]
    [TestCase(-2.5, "-3°C")]
    public void the_temperature_is_the_highest_between_8_and_20_in_whole_degrees(double temperature, string degrees)
    {
        var hours = Day(Monday, temperature).Select(hour => hour.Start.Hour is >= 8 and < 20 ? hour : hour with { Temperature = 30 });

        Outlook(hours, Early).Line.Should().Be($"Droog de hele dag · {degrees}");
    }
}
