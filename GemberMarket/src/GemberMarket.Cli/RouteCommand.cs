using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;
using GemberMarket.Core.Content;
using GemberMarket.Core.Fleet;
using GemberMarket.Core.Game;
using GemberMarket.Core.Map;
using GemberMarket.Core.Routing;
using GemberMarket.Core.Traffic;

namespace GemberMarket.Cli;

/// <summary>
/// <c>route</c> (BUILD_BRIEF §8.6): drives one or more drivers between two sites on the region map at one
/// or more departure times, optionally with an accident, and prints their notes, the bulletins they heard,
/// the roads they took and the delay by cause. Each driver and departure is a separate run.
/// </summary>
internal static class RouteCommand
{
    private const string MapId = "region";
    private const string DefaultAccidentMinutesText = "90";
    private const int DefaultAccidentMinutes = 90;

    public const string Usage =
        "gembermarket route --from <site> --to <site> --depart <hh:mm>[,<hh:mm>…] --driver <id>[,<id>…]\n"
        + "                   [--vehicle <type>] [--accident <segment>@<hh:mm>[-<hh:mm>]] [--seed <n>]\n"
        + "    drives each driver at each departure time on the region map and prints what happened;\n"
        + "    an accident lasts " + DefaultAccidentMinutesText + " minutes unless an end is given";

    public static int Run(IReadOnlyList<string> args, TextWriter output, TextWriter error)
    {
        var options = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var i = 0; i + 1 < args.Count; i += 2)
        {
            if (!args[i].StartsWith("--", StringComparison.Ordinal) || !options.TryAdd(args[i][2..], args[i + 1]))
            {
                return Fail(error, $"Can't read '{args[i]}'.");
            }
        }

        if (args.Count % 2 != 0 || !options.ContainsKey("from") || !options.ContainsKey("to")
            || !options.ContainsKey("depart") || !options.ContainsKey("driver"))
        {
            return Fail(error, "route needs --from, --to, --depart and --driver.");
        }

        var unknown = options.Keys.Except(["from", "to", "depart", "driver", "vehicle", "accident", "seed"]).ToList();
        if (unknown.Count > 0)
        {
            return Fail(error, $"Unknown option --{unknown[0]}.");
        }

        var source = new DirectoryContentSource(RepoLocator.ContentFolder);
        var map = MapLoader.Load(source, MapId);
        var content = TrafficContentLoader.Load(source, map);
        if (!TrySite(map, options["from"], out var from, out var fromName) || !TrySite(map, options["to"], out var to, out var toName))
        {
            return Fail(error, $"Map '{MapId}' has sites {string.Join(", ", map.File.Sites.Select(s => s.Id))}.");
        }

        var departs = new List<int>();
        foreach (var text in options["depart"].Split(','))
        {
            if (!ClockTime.TryParse(text, out var at) || at.Seconds >= ClockTime.SecondsPerDay)
            {
                return Fail(error, $"'{text}' is not a time like 08:00.");
            }

            departs.Add(at.Seconds);
        }

        var drivers = options["driver"].Split(',');
        if (drivers.FirstOrDefault(d => !content.Drivers.Drivers.Any(e => e.Id == d)) is { } missing)
        {
            return Fail(error, $"No driver '{missing}'; drivers are {string.Join(", ", content.Drivers.Drivers.Select(d => d.Id))}.");
        }

        var vehicleId = options.GetValueOrDefault("vehicle", "van");
        if (!content.VehicleTypes.VehicleTypes.Any(v => v.Id == vehicleId))
        {
            return Fail(error, $"No vehicle type '{vehicleId}'; types are {string.Join(", ", content.VehicleTypes.VehicleTypes.Select(v => v.Id))}.");
        }

        ulong seed = 1;
        if (options.TryGetValue("seed", out var seedText) && !ulong.TryParse(seedText, NumberStyles.None, CultureInfo.InvariantCulture, out seed))
        {
            return Fail(error, $"'{seedText}' is not a seed.");
        }

        var incidents = new List<Incident>();
        if (options.TryGetValue("accident", out var accidentText))
        {
            if (!TryAccident(map, content, accidentText, out var accident))
            {
                return Fail(error, $"'{accidentText}' is not <segment>@<hh:mm>[-<hh:mm>] with a segment of '{MapId}'.");
            }

            incidents.Add(accident);
        }

        var model = new CurveTrafficModel(map, content, seed, incidents);
        var graph = new RoadGraph(map);
        var router = new Router(graph, model);
        var radio = new TrafficRadio(model, content);
        var simulator = new DriveSimulator(router, radio, content);
        var vehicle = content.VehicleType(vehicleId);
        foreach (var accident in incidents)
        {
            output.WriteLine($"Accident '{accident.Id}' on {accident.Road} from {GameTime.Format(accident.Start)} to {GameTime.Format(accident.End)}; "
                + $"first on the news at {GameTime.Format(radio.FirstAired(accident))}.");
        }

        foreach (var depart in departs)
        {
            foreach (var driverId in drivers)
            {
                var driver = DriverProfile.Create(map, content, content.Driver(driverId), VehicleClass.Of(vehicle));
                var result = simulator.Drive(driver, from, to, depart, toName);
                output.WriteLine();
                Print(output, map, model, driver, vehicle, fromName, toName, result);
            }
        }

        return 0;
    }

    private static void Print(
        TextWriter output, RoadMap map, ITrafficModel model, DriverProfile driver, VehicleTypeEntry vehicle, string fromName, string toName, DriveResult result)
    {
        var entry = driver.Driver;
        output.WriteLine($"{entry.Name} ({Word(entry.Archetype.ToString())}, {Word(entry.Radio.ToString())} radio) in the {vehicle.Name.ToLowerInvariant()}, "
            + $"{fromName} to {toName}, leaving {GameTime.Format(result.Depart)}");
        output.WriteLine($"  planned: typical {Minutes(result.Planned.Typical)}, worst case {Minutes(result.Planned.Worst)}");
        foreach (var e in result.Events)
        {
            var text = e.Kind == DriveEventKind.Arrived ? "" : e.Text;
            output.WriteLine($"  {GameTime.Format(e.Time)}  {e.Kind,-13} {text}".TrimEnd());
        }

        output.WriteLine($"  roads: {Roads(map, model, result)}");
        var delay = result.Delay;
        output.WriteLine($"  {(result.Arrived ? "arrived" : "stopped")} at {GameTime.Format(result.End)} after {Minutes(result.Seconds)} "
            + $"(free flow {Minutes(result.FreeFlowSeconds)}, delay {Minutes(delay.Total)})");
        var shares = new List<string>();
        for (var i = 0; i < delay.Count; i++)
        {
            var share = delay[i];
            if (Math.Abs(share.Seconds) >= 1)
            {
                var name = Word(share.Cause.ToString());
                shares.Add(share.IncidentId.Length > 0 ? $"{name} ({share.IncidentId}) {Minutes(share.Seconds)}" : $"{name} {Minutes(share.Seconds)}");
            }
        }

        output.WriteLine($"  delay by cause: {(shares.Count == 0 ? "none" : string.Join("; ", shares))}");
    }

    // Consecutive legs on the same road, with the time spent on each and its worst congestion level.
    private static string Roads(RoadMap map, ITrafficModel model, DriveResult result)
    {
        var text = new StringBuilder();
        var i = 0;
        while (i < result.Legs.Count)
        {
            var road = map.Segment(result.Legs[i].Segment).Name;
            var start = result.Legs[i].Enter;
            var level = 0;
            var j = i;
            while (j < result.Legs.Count && map.Segment(result.Legs[j].Segment).Name == road)
            {
                level = Math.Max(level, model.CongestionLevel(result.Legs[j].Segment, result.Legs[j].Enter));
                j++;
            }

            text.Append(text.Length > 0 ? " > " : "").Append(road).Append(' ').Append(Minutes(result.Legs[j - 1].Exit - start));
            if (level > 0)
            {
                text.Append(" [level ").Append(level).Append(']');
            }

            i = j;
        }

        return text.ToString();
    }

    private static bool TrySite(RoadMap map, string id, out int node, out string name)
    {
        var site = map.File.Sites.FirstOrDefault(s => s.Id == id);
        node = -1;
        name = "";
        if (site is null || !map.TryGetNode(site.Node, out node))
        {
            return false;
        }

        name = site.Name;
        return true;
    }

    private static bool TryAccident(RoadMap map, TrafficContent content, string text, [MaybeNullWhen(false)] out Incident accident)
    {
        accident = null;
        var at = text.IndexOf('@', StringComparison.Ordinal);
        if (at < 0 || !map.TryGetSegment(text[..at], out var segment))
        {
            return false;
        }

        var times = text[(at + 1)..];
        var dash = times.IndexOf('-', StringComparison.Ordinal);
        if (!ClockTime.TryParse(dash < 0 ? times : times[..dash], out var start))
        {
            return false;
        }

        var end = new ClockTime(start.Seconds + (DefaultAccidentMinutes * 60));
        if (dash >= 0 && (!ClockTime.TryParse(times[(dash + 1)..], out end) || end.Seconds <= start.Seconds))
        {
            return false;
        }

        accident = Incident.Accident(map, content.Balance.Traffic, "accident-1", segment, start.Seconds, end.Seconds);
        return true;
    }

    private static string Minutes(double seconds) => string.Create(CultureInfo.InvariantCulture, $"{seconds / 60:0.0} min");

    // "DriverUninformed" -> "driver uninformed".
    private static string Word(string name) =>
        string.Concat(name.Select((c, i) => char.IsUpper(c) ? (i > 0 ? " " : "") + char.ToLowerInvariant(c) : c.ToString()));

    private static int Fail(TextWriter error, string message)
    {
        error.WriteLine(message);
        error.WriteLine("Usage: " + Usage);
        return 2;
    }
}
