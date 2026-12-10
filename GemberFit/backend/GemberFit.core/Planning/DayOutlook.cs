using GemberFit.core.Weather;

namespace GemberFit.core.Planning;

/// <summary>
/// What the forecast says about one day between 08:00 and 20:00 (PLAN.md D55, D57). An hour is dry
/// with under 0.1 mm of rain and a rain chance under 40%; an hour the forecast lacks counts as wet.
/// The walk fits a day with a dry stretch at least as long as the walk, and fits today while enough
/// of such a stretch is still to come.
/// </summary>
internal sealed record DayOutlook
{
    /// <summary>The local day.</summary>
    public DateOnly Date { get; init; }

    /// <summary>Dry or wet for the walk, ignoring the time; none without a forecast.</summary>
    public DayWeather Weather { get; init; }

    /// <summary>True when the walk still fits in a dry stretch from the time the plan is made.</summary>
    public bool Walkable { get; init; }

    /// <summary>The weather line, such as "Droog van 12:00 tot 16:00 · 7°C"; empty without a forecast.</summary>
    public string Line { get; init; } = string.Empty;

    /// <summary>Reads a day from the forecast.</summary>
    /// <param name="date">The local day.</param>
    /// <param name="forecast">The forecast, <see cref="Forecast.None"/> when there is none or it is too old.</param>
    /// <param name="now">When the plan is made.</param>
    /// <param name="walkMinutes">The walk's minutes.</param>
    /// <param name="zone">The zone of the days.</param>
    /// <param name="settings">The planner's numbers.</param>
    /// <returns>The outlook.</returns>
    public static DayOutlook Of(DateOnly date, Forecast forecast, DateTimeOffset now, int walkMinutes, TimeZoneInfo zone, PlanSettings settings)
    {
        var from = date.ToDateTime(new TimeOnly(settings.DryFromHour, 0));
        var slots = Slots(from, forecast.Hours ?? [], zone, settings);
        if (!slots.Any(slot => slot.Known))
        {
            return new DayOutlook { Date = date };
        }

        var nowLocal = TimeZoneInfo.ConvertTime(now, zone).DateTime;
        var walk = TimeSpan.FromMinutes(walkMinutes);
        var stretches = Stretches(slots).Select(run => (Start: from.AddHours(run.Start), End: from.AddHours(run.End))).ToArray();
        var fits = stretches.Any(stretch => stretch.End - stretch.Start >= walk);
        var walkable = stretches.Where(stretch => stretch.End - Later(stretch.Start, nowLocal) >= walk).ToArray();
        return new DayOutlook
        {
            Date = date,
            Weather = fits ? DayWeather.Dry : DayWeather.Wet,
            Walkable = walkable.Length > 0,
            Line = $"{Words(slots, from, walkable, nowLocal)} · {Degrees(slots.Where(slot => slot.Known).Max(slot => slot.Temperature))}",
        };
    }

    /// <summary>The window's hours, from 08:00 on.</summary>
    private static Slot[] Slots(DateTime from, IReadOnlyList<ForecastHour> hours, TimeZoneInfo zone, PlanSettings settings)
    {
        var slots = new Slot[settings.DryToHour - settings.DryFromHour];
        foreach (var hour in hours)
        {
            var offset = TimeZoneInfo.ConvertTime(hour.Start, zone).DateTime - from;
            var index = offset.Ticks / TimeSpan.TicksPerHour;
            if (offset.Ticks >= 0 && offset.Ticks % TimeSpan.TicksPerHour == 0 && index < slots.Length)
            {
                var dry = hour.RainMillimetres < settings.DryMaxMillimetres && hour.RainChance < settings.DryMaxChance;
                slots[index] = new Slot(Known: true, Dry: dry, hour.Temperature);
            }
        }

        return slots;
    }

    /// <summary>The runs of dry hours, as slot indexes: start included, end excluded.</summary>
    private static IEnumerable<(int Start, int End)> Stretches(Slot[] slots)
    {
        var start = -1;
        for (var i = 0; i <= slots.Length; i++)
        {
            var dry = i < slots.Length && slots[i].IsDry;
            if (dry && start < 0)
            {
                start = i;
            }
            else if (!dry && start >= 0)
            {
                yield return (start, i);
                start = -1;
            }
        }
    }

    /// <summary>
    /// "Droog de hele dag", "Regen de hele dag", the first dry stretch the walk fits in, or else what
    /// the weather does from now: "Regen vanaf 11:00" or "Droog tot 20:00".
    /// </summary>
    private static string Words(Slot[] slots, DateTime from, (DateTime Start, DateTime End)[] walkable, DateTime nowLocal)
    {
        if (slots.All(slot => slot.IsDry))
        {
            return "Droog de hele dag";
        }

        if (!slots.Any(slot => slot.IsDry))
        {
            return "Regen de hele dag";
        }

        if (walkable.Length > 0)
        {
            return $"Droog van {Clock(walkable[0].Start)} tot {Clock(walkable[0].End)}";
        }

        var now = Math.Clamp((int)Math.Floor((nowLocal - from).TotalHours), 0, slots.Length - 1);
        if (!slots[now].IsDry)
        {
            var start = now;
            while (start > 0 && !slots[start - 1].IsDry)
            {
                start--;
            }

            return $"Regen vanaf {Clock(from.AddHours(start))}";
        }

        var end = now;
        while (end < slots.Length && slots[end].IsDry)
        {
            end++;
        }

        return end == slots.Length ? $"Droog tot {Clock(from.AddHours(end))}" : $"Regen vanaf {Clock(from.AddHours(end))}";
    }

    private static DateTime Later(DateTime a, DateTime b) => a > b ? a : b;

    private static string Clock(DateTime time) => time.ToString("HH:mm", CultureInfo.InvariantCulture);

    /// <summary>The window's highest temperature in whole degrees: "6°C".</summary>
    private static string Degrees(double temperature)
        => string.Create(CultureInfo.InvariantCulture, $"{(int)Math.Round(temperature, MidpointRounding.AwayFromZero)}°C");

    /// <summary>One hour of the window; an hour the forecast lacks is not known, and not dry.</summary>
    private readonly record struct Slot(bool Known, bool Dry, double Temperature)
    {
        public bool IsDry => Known && Dry;
    }
}
