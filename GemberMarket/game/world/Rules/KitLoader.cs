using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using GemberMarket.Core.Content;
using GemberMarket.Core.Game;
using GemberMarket.Core.Map;
using GemberMarket.Presentation.World.Buildings;
using GemberMarket.Presentation.World.Traffic;

namespace GemberMarket.Presentation.World.Rules;

/// <summary>
/// Reads the world's rules from game/world/ as strictly as Core reads content (camelCase, unknown properties
/// and nulls are errors) and checks them, so a typo fails loudly instead of building a strange town.
/// </summary>
internal static class KitLoader
{
    /// <summary>The building kit's file, relative to the world folder.</summary>
    public const string BuildingsFile = "kit/buildings.json";

    /// <summary>The street rules' file, relative to the world folder.</summary>
    public const string StreetsFile = "kit/streets.json";

    /// <summary>The models' file, relative to the world folder.</summary>
    public const string ModelsFile = "kit/models.json";

    /// <summary>The placed models' file, relative to the world folder.</summary>
    public const string PlacementsFile = "placements.json";

    /// <summary>The screenshot views' file, relative to the world folder.</summary>
    public const string ShotsFile = "shots.json";

    /// <summary>The decorative traffic's file, relative to the world folder.</summary>
    public const string TrafficFile = "kit/traffic.json";

    /// <summary>The living street's file, relative to the world folder.</summary>
    public const string StreetFile = "street.json";

    /// <summary>The largest angle the e-van's rear doors open to, in degrees.</summary>
    public const double MaxDoorAngle = 260;

    /// <summary>Loads and checks all seven files.</summary>
    /// <param name="source">The world folder, e.g. res://world/.</param>
    /// <returns>The kit.</returns>
    /// <exception cref="InvalidDataException">A file is missing, malformed or breaks a rule; lists every problem.</exception>
    public static Kit Load(IContentSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var problems = new List<string>();
        if (TryRead<BuildingRules>(source, BuildingsFile, problems, out var buildings))
        {
            Check(buildings, problems);
        }

        if (TryRead<StreetRules>(source, StreetsFile, problems, out var streets))
        {
            Check(streets, problems);
        }

        if (TryRead<ModelList>(source, ModelsFile, problems, out var models))
        {
            Check(models, problems);
        }

        // Cross-file checks only against files that were read, so one broken file doesn't flood the report.
        var modelIds = models is null ? [] : models.Models.Select(m => m.Id).ToHashSet(StringComparer.Ordinal);
        if (TryRead<PlacementList>(source, PlacementsFile, problems, out var placements))
        {
            Check(placements, modelIds, models is not null, problems);
        }

        var placementIds = placements is null ? [] : placements.Placements.Select(p => p.Id).ToHashSet(StringComparer.Ordinal);
        if (TryRead<ShotList>(source, ShotsFile, problems, out var shots))
        {
            Check(shots, placementIds, placements is not null, problems);
        }

        if (TryRead<TrafficRules>(source, TrafficFile, problems, out var traffic))
        {
            Check(traffic, problems);
        }

        var shotIds = shots is null ? [] : shots.Shots.Select(s => s.Id).ToHashSet(StringComparer.Ordinal);
        if (TryRead<LivingStreetRules>(source, StreetFile, problems, out var street))
        {
            Check(street, modelIds, models is not null, shotIds, shots is not null, problems);
        }

        if (problems.Count > 0)
        {
            throw new InvalidDataException("The world's rules have problems:\n  " + string.Join("\n  ", problems));
        }

        // No problems means every file was read.
        return new Kit(buildings!, streets!, models!, placements!, shots!, traffic!, street!);
    }

    private static bool TryRead<T>(IContentSource source, string path, List<string> problems, [MaybeNullWhen(false)] out T value)
        where T : class
    {
        value = null;
        if (!source.Exists(path))
        {
            problems.Add($"{path}: file is missing");
            return false;
        }

        try
        {
            value = JsonSerializer.Deserialize<T>(source.ReadText(path), ContentJson.Options);
        }
        catch (JsonException ex)
        {
            problems.Add($"{path}: {ex.Path}: {ex.Message}");
            return false;
        }

        if (value is null)
        {
            problems.Add($"{path}: file is null");
            return false;
        }

        return true;
    }

    private static void Check(BuildingRules rules, List<string> problems)
    {
        var file = BuildingsFile;
        Require(rules.Bevel is >= 0 and <= 0.5, $"{file}: bevel must be 0–0.5 m", problems);
        Colours(file + ": brand", [rules.Brand.Green, rules.Brand.Orange, rules.Brand.Sign], problems);
        Colours(file + ": finishes", rules.Finishes.Keys.ToList(), problems);
        Require(rules.Finishes.Values.All(f => f is Finish.Brick or Finish.Render or Finish.Tile or Finish.Slate), $"{file}: finishes may name brick, render, tile or slate", problems);
        Require(rules.Brand.Name.Length > 0, $"{file}: brand.name is empty", problems);
        Require(rules.Brand.Font.StartsWith("res://", StringComparison.Ordinal), $"{file}: brand.font must be a res:// path", problems);
        Require(rules.Lots.Count > 0, $"{file}: lots is empty", problems);
        foreach (var group in rules.Lots.GroupBy(l => l.Kind).Where(g => g.Count() > 1))
        {
            problems.Add($"{file}: lot kind '{group.Key}' has {group.Count()} entries");
        }

        foreach (var lot in rules.Lots)
        {
            var at = $"{file}: lots[{lot.Kind}]";
            Require(lot.Kind != LotKind.None, $"{at}: kind is none", problems);
            Require(lot.Width.IsValid(1, 300), $"{at}: width must be [min, max] within 1–300 m", problems);
            Require(lot.Depth.IsValid(1, 300), $"{at}: depth must be [min, max] within 1–300 m", problems);
            Require(lot.Floors.IsValid(1, 30), $"{at}: floors must be [min, max] within 1–30", problems);
            Require(lot.GroundFloorHeight.IsValid(2, 15), $"{at}: groundFloorHeight must be within 2–15 m", problems);
            Require(lot.FloorHeight.IsValid(2, 6), $"{at}: floorHeight must be within 2–6 m", problems);
            Require(lot.GroupSize.IsValid(1, 50), $"{at}: groupSize must be within 1–50", problems);
            Require(lot.BayWidth is >= 0.8 and <= 20, $"{at}: bayWidth must be 0.8–20 m", problems);
            Require(lot.WindowWidth.IsValid(0.3, 10), $"{at}: windowWidth must be within 0.3–10 m", problems);
            Require(lot.WindowHeight is > 0.1 and < 0.9, $"{at}: windowHeight must be a share between 0.1 and 0.9", problems);
            Require(lot.RoofPitch.IsValid(0, 75), $"{at}: roofPitch must be within 0–75°", problems);
            Weights(at + ": roofs", lot.Roofs, problems);
            Weights(at + ": groundFloors", lot.GroundFloors, problems);
            if (lot.Roofs.ContainsKey(RoofType.FrontGable))
            {
                Weights(at + ": gables", lot.Gables, problems);
            }

            Colours(at + ": walls", lot.Walls, problems);
            Colours(at + ": trims", lot.Trims, problems);
            Colours(at + ": roofColours", lot.RoofColours, problems);
            Colours(at + ": doors", lot.Doors, problems);
            Colours(at + ": shops", lot.Shops, problems);
            foreach (var (name, chance) in new[] { ("hoistBeam", lot.HoistBeam), ("dormers", lot.Dormers), ("awnings", lot.Awnings), ("shutters", lot.Shutters), ("sideWindows", lot.SideWindows) })
            {
                Require(chance is >= 0 and <= 1, $"{at}: {name} is a chance, 0–1", problems);
            }
        }
    }

    private static void Check(StreetRules rules, List<string> problems)
    {
        var file = StreetsFile;
        foreach (var type in Enum.GetValues<RoadType>().Where(t => t != RoadType.None))
        {
            if (!rules.Roads.TryGetValue(type, out var road))
            {
                problems.Add($"{file}: roads has no entry for '{type}'");
                continue;
            }

            Require(road.LaneWidth is >= 2 and <= 5, $"{file}: roads[{type}].laneWidth must be 2–5 m", problems);
            Require(road.HalfWidth is >= 0 and <= 30, $"{file}: roads[{type}].halfWidth must be 0–30 m", problems);
            Colours($"{file}: roads[{type}]", [road.Surface], problems);
        }

        Require(!rules.Roads.ContainsKey(RoadType.None) && !rules.Areas.ContainsKey(AreaKind.None), $"{file}: 'none' is not a road type or area kind", problems);
        Require(rules.BikeLane.Width is > 0.5 and < 4, $"{file}: bikeLane.width must be 0.5–4 m", problems);
        Require(rules.Marking.Width > 0 && rules.Marking.Dash > 0 && rules.Marking.Gap >= 0, $"{file}: marking needs a width and dash", problems);
        Require(rules.Kerb.Width > 0 && rules.Kerb.Height >= 0, $"{file}: kerb needs a width", problems);
        Require(rules.Water.Level is < -0.3 and > -5, $"{file}: water.level must be between -5 and -0.3 m", problems);
        Require(rules.Water.CopingWidth > 0, $"{file}: water.copingWidth must be positive", problems);
        Require(rules.Water.Shore > 0, $"{file}: water.shore must be positive", problems);
        Require(rules.Bridge.MaxArch > 2 && rules.Bridge.Pier > 0 && rules.Bridge.Footway >= 0 && rules.Bridge.Landing >= 0, $"{file}: bridge sizes must be positive", problems);
        Require(rules.Gate.PassageHeight < rules.Gate.BlockHeight && rules.Gate.BlockHeight < rules.Gate.TowerHeight, $"{file}: gate heights must rise: passage, block, tower", problems);
        var furniture = rules.Furniture;
        Require(furniture.QuayTreeSpacing > 1 && furniture.GardenTreeSpacing > 1 && furniture.ParkTreeSpacing > 1 && furniture.MeadowTreeSpacing > 1 && furniture.LampSpacing > 1 && furniture.BollardSpacing > 0.5, $"{file}: furniture spacings must be positive", problems);
        Require(furniture.GardenTreeChance is >= 0 and <= 1 && furniture.ParkTreeChance is >= 0 and <= 1 && furniture.MeadowTreeChance is >= 0 and <= 1, $"{file}: furniture chances must be 0–1", problems);
        Colours(file, [rules.Pavement, rules.Meadow, rules.BikeLane.Colour, rules.Marking.Colour, rules.Kerb.Colour, rules.Water.Wall, rules.Water.Coping, rules.Water.Shallow, rules.Water.Deep, rules.Bridge.Brick, rules.Bridge.Stone, rules.Gate.Brick, rules.Gate.Stone, rules.Gate.Roof, furniture.Trunk, furniture.Lamp, furniture.Bollard], problems);
        Colours(file + ": areas", rules.Areas.Values.ToList(), problems);
        Require(furniture.TreeHeight.IsValid(2, 30) && furniture.CrownRadius.IsValid(0.5, 10) && furniture.GardenTreeScale is > 0.2 and <= 1.5, $"{file}: tree sizes out of range", problems);
        Colours(file + ": furniture.treeGreens", furniture.TreeGreens, problems);
    }

    private static void Check(ModelList list, List<string> problems)
    {
        var file = ModelsFile;
        Require(list.Models.Any(m => m.Id == StoreFrontBuilder.ModelId), $"{file}: needs the stores' front, model '{StoreFrontBuilder.ModelId}'", problems);
        foreach (var model in list.Models)
        {
            Require(IsId(model.Id), $"{file}: model id '{model.Id}' must be lowercase letters, digits and hyphens", problems);
            Require(model.Scene.StartsWith("res://", StringComparison.Ordinal), $"{file}: model '{model.Id}' scene must be a res:// path", problems);
            Require(model.Scale.Count == 3 && model.Scale.All(v => v is > 0 and <= 100), $"{file}: model '{model.Id}' scale must be three numbers, 0–100", problems);
            Require(model.Turn is > -360 and < 360, $"{file}: model '{model.Id}' turn must be between -360 and 360°", problems);
        }

        Unique(file, "model id", list.Models.Select(m => m.Id), problems);
    }

    private static void Check(PlacementList list, HashSet<string> models, bool checkModels, List<string> problems)
    {
        var file = PlacementsFile;
        foreach (var placement in list.Placements)
        {
            var at = $"{file}: placement '{placement.Id}'";
            Require(IsId(placement.Id), $"{at}: id must be lowercase letters, digits and hyphens", problems);
            Require(!checkModels || models.Contains(placement.Model), $"{at}: no model '{placement.Model}' in {ModelsFile}", problems);
            Require((placement.Segment.Length > 0) != (placement.Lot.Length > 0), $"{at}: needs exactly one of segment and lot", problems);
            Require(placement.At is >= 0 and <= 1, $"{at}: at must be 0–1", problems);
            Require(placement.Turn is > -360 and < 360, $"{at}: turn must be between -360 and 360°", problems);
            Require(placement.Lot.Length > 0 || placement.Along == 0, $"{at}: along is for lots only", problems);
            Require(placement.Doors is >= 0 and <= MaxDoorAngle, $"{at}: doors must be 0–{MaxDoorAngle}°", problems);
            Require(placement.Pave.Length == 0 || (placement.Lot.Length > 0 && Palette.IsValid(placement.Pave)), $"{at}: pave is a colour like #8E9193, for lots only", problems);
        }

        Unique(file, "placement id", list.Placements.Select(p => p.Id), problems);
    }

    private static void Check(ShotList list, HashSet<string> placements, bool checkPlacements, List<string> problems)
    {
        var file = ShotsFile;
        Require(list.Shots.Count > 0, $"{file}: shots is empty", problems);
        foreach (var shot in list.Shots)
        {
            var targets = new[] { shot.Site, shot.Area, shot.Segment, shot.Placement, shot.Vehicle }.Count(t => t.Length > 0);
            Require(IsId(shot.Id), $"{file}: shot id '{shot.Id}' must be lowercase letters, digits and hyphens", problems);
            Require(targets == 1, $"{file}: shot '{shot.Id}' needs exactly one of site, area, segment, placement and vehicle", problems);
            Require(shot.Time.Length == 0 || ClockTime.TryParse(shot.Time, out _), $"{file}: shot '{shot.Id}' time must be \"HH:mm\" or \"HH:mm:ss\"", problems);
            Require(shot.Placement.Length == 0 || !checkPlacements || placements.Contains(shot.Placement), $"{file}: shot '{shot.Id}' looks at placement '{shot.Placement}', which {PlacementsFile} lacks", problems);
            Require(shot.Pitch is > 5 and <= 90, $"{file}: shot '{shot.Id}' pitch must be 5–90°", problems);
            Require(shot.Distance > 1, $"{file}: shot '{shot.Id}' distance must be positive", problems);
            Require(shot.At is >= 0 and <= 1, $"{file}: shot '{shot.Id}' at must be 0–1", problems);
            var sun = shot.Sun;
            if (sun.Elevation != 0)
            {
                Require(sun.Elevation is >= 2 and <= 90, $"{file}: shot '{shot.Id}' sun.elevation must be 2–90°", problems);
                Require(sun.Turn is > -360 and < 360, $"{file}: shot '{shot.Id}' sun.turn must be between -360 and 360°", problems);
                Require(Palette.IsValid(sun.Colour), $"{file}: shot '{shot.Id}' sun.colour is a colour like #FFC48A", problems);
                Require(sun.Energy is > 0 and <= 16, $"{file}: shot '{shot.Id}' sun.energy must be above 0 and at most 16", problems);
            }
        }

        Unique(file, "shot id", list.Shots.Select(s => s.Id), problems);
    }

    private static void Check(TrafficRules rules, List<string> problems)
    {
        var file = TrafficFile;
        Require(rules.Step is > 0.005 and <= 0.25, $"{file}: step must be 0.005–0.25 s", problems);
        Require(rules.JamSpacing is >= 3 and <= 20, $"{file}: jamSpacing must be 3–20 m", problems);
        Require(rules.FlowShare is > 0 and <= 1, $"{file}: flowShare must be above 0 and at most 1", problems);
        Require(rules.BikeLaneShare is >= 0 and <= 2, $"{file}: bikeLaneShare must be 0–2", problems);
        Require(rules.BrakeLight is > 0 and <= 5, $"{file}: brakeLight must be 0–5 m/s²", problems);
        Require(rules.CrankTurn is >= 1 and <= 10, $"{file}: crankTurn must be 1–10 m", problems);
        foreach (var type in Enum.GetValues<RoadType>().Where(t => t != RoadType.None))
        {
            Require(rules.Speeds.TryGetValue(type, out var speed) && speed is > 0 and <= 130, $"{file}: speeds needs '{type}', 1–130 km/h", problems);
            Require(rules.CarShare.TryGetValue(type, out var share) && share is >= 0 and <= 1, $"{file}: carShare needs '{type}', 0–1", problems);
            Require(rules.Pedestrians.PerMetre.TryGetValue(type, out var perMetre) && perMetre is >= 0 and <= 1, $"{file}: pedestrians.perMetre needs '{type}', 0–1", problems);
        }

        foreach (var (name, driver) in new[] { ("cars", rules.Cars), ("bikes", rules.Bikes) })
        {
            Require(driver.Speed is >= 0 and <= 130, $"{file}: {name}.speed must be 0–130 km/h", problems);
            Require(driver.Accel is > 0.1 and <= 6 && driver.Brake is > 0.1 and <= 9, $"{file}: {name}.accel and brake must be 0.1–6 and 0.1–9 m/s²", problems);
            Require(driver.Headway is > 0 and <= 4 && driver.MinGap is > 0 and <= 10, $"{file}: {name}.headway and minGap must be positive", problems);
            Require(driver.Spread is >= 0 and < 0.5, $"{file}: {name}.spread must be 0–0.5", problems);
            Require(Math.Abs(driver.Kerb) <= 2, $"{file}: {name}.kerb must be within 2 m of the lane's middle", problems);
            Require(driver.Trip.IsValid(10, 100000), $"{file}: {name}.trip must be within 10–100000 m", problems);
        }

        Require(rules.Bikes.Speed > 0, $"{file}: bikes.speed must be set", problems);
        var junctions = rules.Junctions;
        Require(junctions.Look > 0 && junctions.GiveWay >= 0 && junctions.VanReach > 0 && junctions.Corner > 0 && junctions.Escort >= 0 && junctions.Reroute > 0, $"{file}: junctions' distances and times must be positive", problems);
        Require(junctions.Squeeze is > 0 and <= 50 && junctions.SqueezeGap is >= 0 and <= 2, $"{file}: junctions.squeeze must be above 0 and at most 50 km/h, and squeezeGap 0–2 m", problems);
        Require(junctions.Stuck >= 10, $"{file}: junctions.stuck must be at least 10 s", problems);
        var people = rules.Pedestrians;
        Require(people.Speed.IsValid(0.3, 3) && people.Walk.IsValid(1, 2000), $"{file}: pedestrians.speed must be within 0.3–3 m/s and walk within 1–2000 m", problems);
        Require(people.Stride is > 0.3 and <= 3 && people.Reach is > 0 and <= 60 && people.Inset is >= 0 and <= 3, $"{file}: pedestrians.stride, reach or inset out of range", problems);
        Require(rules.Models.Count > 0, $"{file}: models is empty", problems);
        foreach (var model in rules.Models)
        {
            var at = $"{file}: model '{model.Id}'";
            Require(IsId(model.Id), $"{at}: id must be lowercase letters, digits and hyphens", problems);
            Require(model.Shape != CarShape.None, $"{at}: shape is none", problems);
            Require(model.Length is >= 2.5 and <= 8 && model.Width is >= 1.2 and <= 2.6 && model.Height is >= 1 and <= 3.2, $"{at}: size out of range", problems);
            Require(model.Weight > 0, $"{at}: weight must be positive", problems);
        }

        Unique(file, "model id", rules.Models.Select(m => m.Id), problems);
        var colours = rules.Colours;
        foreach (var (name, list) in new[] { ("paints", colours.Paints), ("bikes", colours.Bikes), ("shirts", colours.Shirts), ("trousers", colours.Trousers), ("skins", colours.Skins), ("hairs", colours.Hairs) })
        {
            Colours($"{file}: colours.{name}", list, problems);
            Require(list.Count < DecorPalette.Size, $"{file}: colours.{name} has more than {DecorPalette.Size - 1} colours (one is kept for the driver)", problems);
        }
    }

    private static void Check(LivingStreetRules rules, HashSet<string> models, bool checkModels, HashSet<string> shots, bool checkShots, List<string> problems)
    {
        var file = StreetFile;
        Require(IsId(rules.Feed), $"{file}: feed must be a feed id", problems);
        Require(rules.Pace is > 0 and <= 600, $"{file}: pace must be 0–600 game seconds per second", problems);
        Require(rules.WarmUp is >= 0 and <= 3600, $"{file}: warmUp must be 0–3600 s", problems);
        Require(ClockTime.TryParse(rules.ShotTime, out _), $"{file}: shotTime must be \"HH:mm\" or \"HH:mm:ss\"", problems);
        Require(rules.Liveries.Count > 0, $"{file}: liveries is empty", problems);
        foreach (var (livery, model) in rules.Liveries)
        {
            Require(!checkModels || models.Contains(model), $"{file}: livery '{livery}' wears model '{model}', which {ModelsFile} lacks", problems);
        }

        var follow = rules.Follow;
        Require(follow.Vehicle.Length > 0, $"{file}: follow.vehicle is empty", problems);
        Require(follow.Pitch is > 5 and <= 90 && follow.Distance > 1, $"{file}: follow.pitch must be 5–90° and distance positive", problems);
        Require(follow.Lag is >= 0 and <= 10 && follow.Lead is >= 0 and <= 30, $"{file}: follow.lag must be 0–10 s and lead 0–30 s", problems);
        var delivery = rules.Delivery;
        Require(delivery.PullOver is >= 0 and <= 3 && delivery.PullDistance is > 1 and <= 60, $"{file}: delivery.pullOver must be 0–3 m and pullDistance 1–60 m", problems);
        Require(delivery.DoorAngle is >= 0 and <= MaxDoorAngle && delivery.DoorFold is >= 0 and <= MaxDoorAngle && delivery.DoorSeconds is > 0 and <= 30, $"{file}: delivery.doorAngle and doorFold must be 0–{MaxDoorAngle}° and doorSeconds 0–30 s", problems);
        Require(delivery.Blink is > 0.1 and <= 5 && delivery.Walk is > 0.2 and <= 3 && delivery.Load > 0 && delivery.Inside >= 0, $"{file}: delivery's blink, walk, load or inside out of range", problems);
        Require(delivery.Cages.Count is > 0 and <= 5 && delivery.Cages.All(c => c is CargoLoad.Ambient or CargoLoad.Chilled), $"{file}: delivery.cages must hold 1–5 ambient or chilled cages (Q45)", problems);
        Colours($"{file}: delivery", [delivery.BrakeLight, delivery.Hazard, delivery.CrewShirt, delivery.CrewTrousers], problems);
        var capture = rules.Capture;
        Require(ClockTime.TryParse(capture.Start, out _), $"{file}: capture.start must be \"HH:mm\" or \"HH:mm:ss\"", problems);
        Require(capture.Seconds is > 0 and <= 600 && capture.Pace is > 0 and <= 600 && capture.Fps is >= 1 and <= 120 && capture.Distance > 1, $"{file}: capture's seconds, pace, fps or distance out of range", problems);
        var perf = rules.Perf;
        Require(ClockTime.TryParse(perf.Start, out _), $"{file}: perf.start must be \"HH:mm\" or \"HH:mm:ss\"", problems);
        Require(perf.Frames is >= 10 and <= 100000 && perf.WarmUpFrames >= 0 && perf.StepPerFrame is >= 0 and <= 10, $"{file}: perf's frames, warmUpFrames or stepPerFrame out of range", problems);
        Require(perf.Views.Count >= 2, $"{file}: perf.views needs at least two views to fly between", problems);
        foreach (var view in perf.Views)
        {
            Require(!checkShots || shots.Contains(view), $"{file}: perf.views names '{view}', which {ShotsFile} lacks", problems);
        }
    }

    private static bool IsId(string id) => id.Length > 0 && id.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '-');

    private static void Unique(string file, string what, IEnumerable<string> ids, List<string> problems)
    {
        foreach (var group in ids.GroupBy(id => id, StringComparer.Ordinal).Where(g => g.Count() > 1))
        {
            problems.Add($"{file}: {what} '{group.Key}' is used {group.Count()} times");
        }
    }

    private static void Weights<T>(string at, IReadOnlyDictionary<T, double> weights, List<string> problems)
        where T : struct, Enum
    {
        Require(weights.Count > 0, $"{at}: needs at least one part", problems);
        Require(weights.All(w => w.Value > 0), $"{at}: weights must be positive", problems);
        Require(!weights.ContainsKey(default), $"{at}: 'none' is not a part", problems);
    }

    private static void Colours(string at, IReadOnlyList<string> colours, List<string> problems)
    {
        Require(colours.Count > 0, $"{at}: needs at least one colour", problems);
        foreach (var colour in colours.Where(c => !Palette.IsValid(c)))
        {
            problems.Add($"{at}: '{colour}' is not a colour like #1F5C4A");
        }
    }

    private static void Require(bool condition, string problem, List<string> problems)
    {
        if (!condition)
        {
            problems.Add(problem);
        }
    }
}
