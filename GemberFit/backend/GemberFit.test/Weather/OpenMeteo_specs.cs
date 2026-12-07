using GemberFit.Api.Weather;
using GemberFit.infrastructure.Adapters;
using GemberFit.infrastructure.OpenMeteo;
using Microsoft.Extensions.Configuration;

namespace GemberFit.test.Weather;

public sealed class OpenMeteo_specs
{
    /// <summary>Monday 7 December 2026, 11:00, 12:00 and 13:00 in Amsterdam, in Unix seconds.</summary>
    private const string Answer = """
        {
          "latitude": 52.1,
          "longitude": 5.18,
          "utc_offset_seconds": 3600,
          "hourly_units": { "time": "unixtime", "temperature_2m": "°C", "precipitation": "mm", "precipitation_probability": "%" },
          "hourly": {
            "time": [1796637600, 1796641200, 1796644800],
            "temperature_2m": [6.1, 6.6, null],
            "precipitation": [0.0, 0.3, 0.0],
            "precipitation_probability": [5, 55, 10]
          }
        }
        """;

    private static readonly DateTimeOffset FetchedAt = new DateTimeOffset(2026, 12, 07, 10, 00, 00, TimeSpan.Zero);

    [Test]
    public void an_hour_takes_the_rain_stamped_at_its_end_and_the_temperature_at_its_start()
    {
        var forecast = OpenMeteoForecast.Parse(Answer, FetchedAt);

        forecast.IsValid.Should().BeTrue();
        forecast.Value.FetchedAt.Should().Be(FetchedAt);
        forecast.Value.Hours.Should().Equal(
            new ForecastHour { Start = new DateTimeOffset(2026, 12, 07, 10, 00, 00, TimeSpan.Zero), RainMillimetres = 0.3, RainChance = 55, Temperature = 6.1 },
            new ForecastHour { Start = new DateTimeOffset(2026, 12, 07, 11, 00, 00, TimeSpan.Zero), RainMillimetres = 0.0, RainChance = 10, Temperature = 6.6 });
    }

    [Test]
    public void an_answer_without_hours_is_refused()
    {
        OpenMeteoForecast.Parse("""{ "error": true, "reason": "Latitude must be in range of -90 to 90°." }""", FetchedAt).IsValid.Should().BeFalse();
        OpenMeteoForecast.Parse("not json", FetchedAt).IsValid.Should().BeFalse();
    }

    [Test]
    public void lists_of_different_lengths_are_refused()
    {
        var answer = Answer.Replace("[5, 55, 10]", "[5, 55]", StringComparison.Ordinal);

        OpenMeteoForecast.Parse(answer, FetchedAt).Errors.Single().Message.Should().Contain("differ in length");
    }

    [Test]
    public void the_request_asks_for_knmi_s_hours_in_unix_seconds_with_the_days_of_the_zone()
    {
        var uri = OpenMeteoForecastSource.RequestUri(new OpenMeteoSettings { Latitude = 52.1, Longitude = 5.18 });

        uri.ToString().Should().Be(
            "v1/forecast?latitude=52.10&longitude=5.18&hourly=temperature_2m,precipitation,precipitation_probability"
            + "&models=knmi_seamless&timezone=Europe%2FAmsterdam&timeformat=unixtime&forecast_days=7");
    }

    [TestCase("", "5.18")]
    [TestCase("52.10", " ")]
    public void without_both_coordinates_no_forecast_is_fetched(string latitude, string longitude)
    {
        WeatherConfiguration.IsSet(Configuration(latitude, longitude)).Should().BeFalse();
    }

    [Test]
    public void the_coordinates_are_read_with_a_decimal_point_and_rounded_to_two_decimals()
    {
        var configuration = Configuration("52.0987", "5.1801");

        WeatherConfiguration.IsSet(configuration).Should().BeTrue();
        WeatherConfiguration.Settings(configuration, "Europe/Amsterdam").Should().BeEquivalentTo(new { Latitude = 52.10, Longitude = 5.18, Model = "knmi_seamless", Days = 7 });
    }

    [TestCase("52,10")]
    [TestCase("91")]
    [TestCase("home")]
    public void a_coordinate_that_is_not_one_stops_the_start(string latitude)
    {
        FluentActions.Invoking(() => WeatherConfiguration.Settings(Configuration(latitude, "5.18"), "Europe/Amsterdam"))
            .Should().Throw<InvalidOperationException>().WithMessage("Weather:Latitude*");
    }

    private static IConfiguration Configuration(string latitude, string longitude)
        => new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string>
            {
                ["Weather:BaseAddress"] = "https://api.open-meteo.com/",
                ["Weather:Latitude"] = latitude,
                ["Weather:Longitude"] = longitude,
            })
            .Build();
}
