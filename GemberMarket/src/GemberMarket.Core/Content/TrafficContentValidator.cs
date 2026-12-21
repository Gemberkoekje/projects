using GemberMarket.Core.Fleet;
using GemberMarket.Core.Game;
using GemberMarket.Core.Map;
using GemberMarket.Core.Staff;
using GemberMarket.Core.Text;

namespace GemberMarket.Core.Content;

/// <summary>
/// The checks on the traffic content (BUILD_BRIEF §9.3): every road type and archetype has one entry, every
/// curve covers the whole day with factors of at least 1, the variation stays positive, references resolve
/// against the map, and text templates use only the tokens the game fills.
/// </summary>
internal sealed class TrafficContentValidator
{
    private const int MinimumSpeed = 5;
    private const int MaximumSpeed = 130;
    private const double MaximumFactor = 20;

    // The slowest a trip may be against its pattern's lower edge: v = 1 + spread × shape must stay above this.
    private const double MinimumVariation = 0.2;
    private readonly TrafficContent content;
    private readonly RoadMap map;
    private readonly List<ContentProblem> problems = [];

    private TrafficContentValidator(TrafficContent content, RoadMap map)
    {
        this.content = content;
        this.map = map;
    }

    /// <summary>Every problem in the traffic content.</summary>
    public static List<ContentProblem> Validate(TrafficContent content, RoadMap map)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(map);
        var validator = new TrafficContentValidator(content, map);
        validator.CheckRoadTypes();
        validator.CheckBalance();
        validator.CheckDrivers();
        validator.CheckVehicleTypes();
        validator.CheckTexts();
        return validator.problems;
    }

    private void CheckRoadTypes()
    {
        const string file = TrafficContentLoader.RoadTypesPath;
        var roadTypes = content.RoadTypes;
        var curveIds = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < roadTypes.Curves.Count; i++)
        {
            var curve = roadTypes.Curves[i];
            var path = $"$.curves[{i}]";
            CheckId(file, $"{path}.id", curve.Id, curveIds, "curve");
            CheckCurve(file, path, curve);
        }

        var minimumShape = CheckVariation(file, roadTypes.Variation);
        for (var i = 0; i < roadTypes.RoadTypes.Count; i++)
        {
            var entry = roadTypes.RoadTypes[i];
            var path = $"$.roadTypes[{i}]";
            if (entry.Type == RoadType.None)
            {
                Error(file, $"{path}.type", "type is not set");
            }
            else if (roadTypes.RoadTypes.Take(i).Any(r => r.Type == entry.Type))
            {
                Error(file, $"{path}.type", $"{entry.Type} has two entries");
            }

            if (entry.Speed < MinimumSpeed || entry.Speed > MaximumSpeed)
            {
                Error(file, $"{path}.speed", $"speed is {MinimumSpeed} to {MaximumSpeed} km/h");
            }

            if (!curveIds.Contains(entry.Curve))
            {
                Error(file, $"{path}.curve", $"no curve '{entry.Curve}'");
            }

            if (entry.Spread < 0 || 1 + (entry.Spread * minimumShape) < MinimumVariation)
            {
                Error(file, $"{path}.spread", $"spread must be 0 or more and keep the fastest trip above {MinimumVariation} × typical");
            }
        }

        foreach (var type in Enum.GetValues<RoadType>().Where(t => t != RoadType.None))
        {
            if (!roadTypes.RoadTypes.Any(r => r.Type == type))
            {
                Error(file, "$.roadTypes", $"no entry for {type}");
            }
        }

        var segments = map.File.Segments;
        for (var i = 0; i < segments.Count; i++)
        {
            if (segments[i].Curve.Length > 0 && !curveIds.Contains(segments[i].Curve))
            {
                Error($"{MapLoader.Folder}/{map.Id}.json", $"$.segments[{i}].curve", $"no curve '{segments[i].Curve}' in {file}");
            }
        }
    }

    private void CheckCurve(string file, string path, CongestionCurve curve)
    {
        var points = curve.Points;
        if (points.Count < 2)
        {
            Error(file, $"{path}.points", "a curve needs at least two points");
            return;
        }

        if (points[0].At != ClockTime.Midnight)
        {
            Error(file, $"{path}.points[0].at", "a curve starts at 00:00");
        }

        if (points[^1].At != ClockTime.EndOfDay)
        {
            Error(file, $"{path}.points[{points.Count - 1}].at", "a curve ends at 24:00");
        }

        if (Math.Abs(points[0].Factor - points[^1].Factor) > 1e-9)
        {
            Error(file, $"{path}.points", "a curve ends the day where it starts it");
        }

        for (var p = 0; p < points.Count; p++)
        {
            if (p > 0 && points[p].At.Seconds <= points[p - 1].At.Seconds)
            {
                Error(file, $"{path}.points[{p}].at", "times go up");
            }

            if (points[p].Factor < 1 || points[p].Factor > MaximumFactor)
            {
                Error(file, $"{path}.points[{p}].factor", $"a rush-hour factor is 1 to {MaximumFactor}");
            }
        }
    }

    // Checks the quantile function and returns its lowest value, which bounds the fastest trip.
    private double CheckVariation(string file, TripVariationShape variation)
    {
        var quantiles = variation.Quantiles;
        if (quantiles.Count < 2)
        {
            Error(file, "$.variation.quantiles", "the variation needs at least two quantiles");
            return 0;
        }

        if (quantiles[0].P != 0 || quantiles[^1].P != 1)
        {
            Error(file, "$.variation.quantiles", "quantiles run from p 0 to p 1");
        }

        for (var q = 1; q < quantiles.Count; q++)
        {
            if (quantiles[q].P <= quantiles[q - 1].P)
            {
                Error(file, $"$.variation.quantiles[{q}].p", "p goes up");
            }

            if (quantiles[q].Value < quantiles[q - 1].Value)
            {
                Error(file, $"$.variation.quantiles[{q}].value", "values never go down");
            }
        }

        return quantiles.Min(q => q.Value);
    }

    private void CheckBalance()
    {
        const string file = TrafficContentLoader.BalancePath;
        var balance = content.Balance;
        var block = balance.Clock.BlockMinutes;
        if (block < 1 || ClockTime.SecondsPerDay % (block * 60) != 0)
        {
            Error(file, "$.clock.blockMinutes", "a block divides the day into whole blocks");
        }

        if (balance.Clock.GameSecondsPerRealSecond <= 0)
        {
            Error(file, "$.clock.gameSecondsPerRealSecond", "the clock has to move at 1×");
        }

        if (balance.Clock.Speeds.Count == 0 || balance.Clock.Speeds.Any(s => s < 1) || !balance.Clock.Speeds.SequenceEqual(balance.Clock.Speeds.Order().Distinct()))
        {
            Error(file, "$.clock.speeds", "one or more speeds, each 1 or more, going up");
        }

        if (balance.Clock.QuietSpeed < 1)
        {
            Error(file, "$.clock.quietSpeed", "quiet time runs at 1× or faster");
        }

        var traffic = balance.Traffic;
        var levels = traffic.CongestionLevels;
        if (levels.Count != 3 || levels[0] < 1 || levels[1] <= levels[0] || levels[2] <= levels[1])
        {
            Error(file, "$.traffic.congestionLevels", "three thresholds, 1 or more, going up");
        }

        foreach (var (name, factor) in new[]
        {
            ("accidentFactor", traffic.AccidentFactor),
            ("accidentSpillbackFactor", traffic.AccidentSpillbackFactor),
            ("roadworksFactor", traffic.RoadworksFactor),
            ("localEventFactor", traffic.LocalEventFactor),
        })
        {
            if (factor < 1 || factor > MaximumFactor)
            {
                Error(file, $"$.traffic.{name}", $"an incident factor is 1 to {MaximumFactor}");
            }
        }

        if (traffic.SpillbackMetres < 0)
        {
            Error(file, "$.traffic.spillbackMetres", "spillback can't be negative");
        }

        if (traffic.TypicalPercentile <= 0 || traffic.WorstPercentile >= 1 || traffic.TypicalPercentile >= traffic.WorstPercentile)
        {
            Error(file, "$.traffic", "0 < typicalPercentile < worstPercentile < 1");
        }

        var routing = balance.Routing;
        if (routing.UnknownRoadPenalty < 1)
        {
            Error(file, "$.routing.unknownRoadPenalty", "the penalty is 1 or more");
        }

        for (var i = 0; i < routing.Archetypes.Count; i++)
        {
            var entry = routing.Archetypes[i];
            var path = $"$.routing.archetypes[{i}]";
            if (entry.Archetype == DriverArchetype.None)
            {
                Error(file, $"{path}.archetype", "archetype is not set");
            }
            else if (routing.Archetypes.Take(i).Any(a => a.Archetype == entry.Archetype))
            {
                Error(file, $"{path}.archetype", $"{entry.Archetype} has two entries");
            }

            if (entry.SpreadWeight < 0)
            {
                Error(file, $"{path}.spreadWeight", "the weight can't be negative");
            }
        }

        foreach (var archetype in Enum.GetValues<DriverArchetype>().Where(a => a != DriverArchetype.None))
        {
            if (!routing.Archetypes.Any(a => a.Archetype == archetype))
            {
                Error(file, "$.routing.archetypes", $"no entry for {archetype}");
            }
        }

        var radio = balance.Radio;
        if (radio.NewsEveryMinutes < 1 || ClockTime.SecondsPerDay % (radio.NewsEveryMinutes * 60) != 0)
        {
            Error(file, "$.radio.newsEveryMinutes", "the news divides the day into whole intervals");
        }

        if (radio.AdvisoryEveryMinutes < 1 || radio.NewsEveryMinutes < 1 || radio.AdvisoryEveryMinutes % radio.NewsEveryMinutes != 0
            || ClockTime.SecondsPerDay % (radio.AdvisoryEveryMinutes * 60) != 0)
        {
            Error(file, "$.radio.advisoryEveryMinutes", "the advisory airs with the news and divides the day into whole intervals");
        }

        if (radio.AdvisoryJamLevel < 1 || radio.AdvisoryJamLevel > 3)
        {
            Error(file, "$.radio.advisoryJamLevel", "a congestion level is 1 to 3");
        }
    }

    private void CheckDrivers()
    {
        const string file = TrafficContentLoader.DriversPath;
        var roadTypesByName = new Dictionary<string, HashSet<RoadType>>(StringComparer.Ordinal);
        foreach (var segment in map.File.Segments)
        {
            if (!roadTypesByName.TryGetValue(segment.Name, out var types))
            {
                roadTypesByName.Add(segment.Name, types = []);
            }

            types.Add(segment.RoadType);
        }

        var ids = new HashSet<string>(StringComparer.Ordinal);
        var drivers = content.Drivers.Drivers;
        for (var i = 0; i < drivers.Count; i++)
        {
            var driver = drivers[i];
            var path = $"$.drivers[{i}]";
            CheckId(file, $"{path}.id", driver.Id, ids, "driver");
            if (string.IsNullOrWhiteSpace(driver.Name))
            {
                Error(file, $"{path}.name", "name is empty");
            }

            if (driver.Archetype == DriverArchetype.None)
            {
                Error(file, $"{path}.archetype", "archetype is not set");
            }

            if (driver.Radio == RadioStation.None)
            {
                Error(file, $"{path}.radio", "radio is not set");
            }

            for (var r = 0; r < driver.KnownRoads.Count; r++)
            {
                var road = driver.KnownRoads[r];
                var roadPath = $"{path}.knownRoads[{r}]";
                if (!roadTypesByName.TryGetValue(road, out var types))
                {
                    Error(file, roadPath, $"the map '{map.Id}' has no road '{road}'");
                }
                else if (types.All(t => t is RoadType.Motorway or RoadType.MainRoad))
                {
                    Warning(file, roadPath, $"every driver knows '{road}' already: it's a motorway or main road");
                }

                if (driver.KnownRoads.Take(r).Contains(road, StringComparer.Ordinal))
                {
                    Error(file, roadPath, $"'{road}' is listed twice");
                }
            }
        }
    }

    private void CheckVehicleTypes()
    {
        const string file = TrafficContentLoader.VehicleTypesPath;
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var types = content.VehicleTypes.VehicleTypes;
        for (var i = 0; i < types.Count; i++)
        {
            var type = types[i];
            var path = $"$.vehicleTypes[{i}]";
            CheckId(file, $"{path}.id", type.Id, ids, "vehicle type");
            if (string.IsNullOrWhiteSpace(type.Name))
            {
                Error(file, $"{path}.name", "name is empty");
            }

            if (type.Size == SizeClass.None)
            {
                Error(file, $"{path}.size", "size is not set");
            }

            if (type.Power == PowerType.None)
            {
                Error(file, $"{path}.power", "power is not set");
            }
        }
    }

    private void CheckTexts()
    {
        var notes = content.DriverNotes;
        CheckTemplate(TrafficContentLoader.DriverNotesPath, "$.via", notes.Via, "driver", "road", "minutes");
        CheckTemplate(TrafficContentLoader.DriverNotesPath, "$.skipping", notes.Skipping, "driver", "road", "reason");
        CheckTemplate(TrafficContentLoader.DriverNotesPath, "$.queue", notes.Queue, "driver", "road", "reason");
        CheckTemplate(TrafficContentLoader.DriverNotesPath, "$.stuck", notes.Stuck, "driver", "place");
        CheckTemplate(TrafficContentLoader.DriverNotesPath, "$.reasons.jam", notes.Reasons.Jam);
        CheckTemplate(TrafficContentLoader.DriverNotesPath, "$.reasons.accident", notes.Reasons.Accident);
        CheckTemplate(TrafficContentLoader.DriverNotesPath, "$.reasons.roadworks", notes.Reasons.Roadworks);
        CheckTemplate(TrafficContentLoader.DriverNotesPath, "$.reasons.localEvent", notes.Reasons.LocalEvent);

        var radio = content.Radio;
        const string file = TrafficContentLoader.RadioPath;
        CheckTemplate(file, "$.bulletin", radio.Bulletin, "time", "items");
        CheckTemplate(file, "$.quiet", radio.Quiet);
        CheckTemplate(file, "$.accident", radio.Accident, "road");
        CheckTemplate(file, "$.roadworks", radio.Roadworks, "road");
        CheckTemplate(file, "$.localEvent", radio.LocalEvent, "road");
        CheckTemplate(file, "$.cleared", radio.Cleared, "road");
        CheckTemplate(file, "$.jam", radio.Jam, "road");
        if (radio.Separator.Length == 0)
        {
            Error(file, "$.separator", "separator is empty");
        }
    }

    private void CheckTemplate(string file, string path, string template, params string[] tokens)
    {
        if (string.IsNullOrWhiteSpace(template))
        {
            Error(file, path, "text is empty");
            return;
        }

        foreach (var token in TextTemplate.UnknownTokens(template, tokens))
        {
            Error(file, path, tokens.Length == 0
                ? $"'{{{token}}}' isn't filled here: this text takes no tokens"
                : $"'{{{token}}}' isn't filled here; the tokens are {string.Join(", ", tokens.Select(t => $"{{{t}}}"))}");
        }
    }

    private void CheckId(string file, string path, string id, HashSet<string> seen, string what)
    {
        if (!ContentReader.IsValidId(id))
        {
            Error(file, path, $"'{id}' is not a valid id (lowercase letters, digits and single dashes)");
        }
        else if (!seen.Add(id))
        {
            Error(file, path, $"two {what}s have the id '{id}'");
        }
    }

    private void Error(string file, string path, string message) =>
        problems.Add(new ContentProblem(ProblemSeverity.Error, file, path, message));

    private void Warning(string file, string path, string message) =>
        problems.Add(new ContentProblem(ProblemSeverity.Warning, file, path, message));
}
