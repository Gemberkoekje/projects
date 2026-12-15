using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using GemberMarket.Core.Content;
using GemberMarket.Core.Map;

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

    /// <summary>The screenshot views' file, relative to the world folder.</summary>
    public const string ShotsFile = "shots.json";

    /// <summary>Loads and checks all three files.</summary>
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

        if (TryRead<ShotList>(source, ShotsFile, problems, out var shots))
        {
            Check(shots, problems);
        }

        if (problems.Count > 0)
        {
            throw new InvalidDataException("The world's rules have problems:\n  " + string.Join("\n  ", problems));
        }

        // No problems means every file was read.
        return new Kit(buildings!, streets!, shots!);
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
        Require(rules.Brand.Name.Length > 0, $"{file}: brand.name is empty", problems);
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
        Require(rules.Bridge.MaxArch > 2 && rules.Bridge.Pier > 0 && rules.Bridge.Footway >= 0 && rules.Bridge.Landing >= 0, $"{file}: bridge sizes must be positive", problems);
        Require(rules.Gate.PassageHeight < rules.Gate.BlockHeight && rules.Gate.BlockHeight < rules.Gate.TowerHeight, $"{file}: gate heights must rise: passage, block, tower", problems);
        var furniture = rules.Furniture;
        Require(furniture.QuayTreeSpacing > 1 && furniture.GardenTreeSpacing > 1 && furniture.ParkTreeSpacing > 1 && furniture.MeadowTreeSpacing > 1 && furniture.LampSpacing > 1 && furniture.BollardSpacing > 0.5, $"{file}: furniture spacings must be positive", problems);
        Require(furniture.GardenTreeChance is >= 0 and <= 1 && furniture.ParkTreeChance is >= 0 and <= 1 && furniture.MeadowTreeChance is >= 0 and <= 1, $"{file}: furniture chances must be 0–1", problems);
        Colours(file, [rules.Pavement, rules.Meadow, rules.BikeLane.Colour, rules.Marking.Colour, rules.Kerb.Colour, rules.Water.Wall, rules.Water.Coping, rules.Bridge.Brick, rules.Bridge.Stone, rules.Gate.Brick, rules.Gate.Stone, rules.Gate.Roof, furniture.Trunk, furniture.Lamp, furniture.Bollard], problems);
        Colours(file + ": areas", rules.Areas.Values.ToList(), problems);
        Require(furniture.TreeHeight.IsValid(2, 30) && furniture.CrownRadius.IsValid(0.5, 10) && furniture.GardenTreeScale is > 0.2 and <= 1.5, $"{file}: tree sizes out of range", problems);
        Colours(file + ": furniture.treeGreens", furniture.TreeGreens, problems);
    }

    private static void Check(ShotList list, List<string> problems)
    {
        var file = ShotsFile;
        Require(list.Shots.Count > 0, $"{file}: shots is empty", problems);
        foreach (var shot in list.Shots)
        {
            var targets = new[] { shot.Site, shot.Area, shot.Segment }.Count(t => t.Length > 0);
            Require(shot.Id.Length > 0 && shot.Id.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '-'), $"{file}: shot id '{shot.Id}' must be lowercase letters, digits and hyphens", problems);
            Require(targets == 1, $"{file}: shot '{shot.Id}' needs exactly one of site, area and segment", problems);
            Require(shot.Pitch is > 5 and <= 90, $"{file}: shot '{shot.Id}' pitch must be 5–90°", problems);
            Require(shot.Distance > 1, $"{file}: shot '{shot.Id}' distance must be positive", problems);
            Require(shot.At is >= 0 and <= 1, $"{file}: shot '{shot.Id}' at must be 0–1", problems);
        }

        foreach (var group in list.Shots.GroupBy(s => s.Id, StringComparer.Ordinal).Where(g => g.Count() > 1))
        {
            problems.Add($"{file}: shot id '{group.Key}' is used {group.Count()} times");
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
