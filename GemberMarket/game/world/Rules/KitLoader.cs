using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using GemberMarket.Core.Content;
using GemberMarket.Core.Map;
using GemberMarket.Presentation.World.Buildings;
using GemberMarket.StreetLife;

namespace GemberMarket.Presentation.World.Rules;

/// <summary>
/// Reads the world's rules from game/world/ as strictly as Core reads content (camelCase, unknown properties
/// and nulls are errors) and checks them, so a typo fails loudly instead of building a strange town.
/// </summary>
internal static partial class KitLoader
{
    /// <summary>The building kit's file, relative to the world folder.</summary>
    public const string BuildingsFile = "kit/buildings.json";

    /// <summary>The street rules' file, relative to the world folder.</summary>
    public const string StreetsFile = "kit/streets.json";

    /// <summary>The models' file, relative to the world folder.</summary>
    public const string ModelsFile = "kit/models.json";

    /// <summary>The sizes' file, relative to the world folder.</summary>
    public const string SizesFile = "sizes.json";

    /// <summary>What the feeds' deliveries need, relative to the world folder.</summary>
    public const string DeliveriesFile = "deliveries.json";

    /// <summary>The street life's file, relative to the world folder.</summary>
    public const string LifeFile = "kit/life.json";

    /// <summary>The road types' file, relative to the content folder.</summary>
    public const string RoadTypesFile = "roadTypes.json";

    /// <summary>The films' folder, relative to the world folder.</summary>
    public const string FilmsFolder = "films";

    /// <summary>The largest angle the e-van's rear doors open to, in degrees.</summary>
    public const double MaxDoorAngle = 260;

    /// <summary>Loads and checks the sizes of place the world can show.</summary>
    /// <param name="source">The world folder, e.g. res://world/.</param>
    /// <returns>The sizes.</returns>
    /// <exception cref="InvalidDataException">The file is missing, malformed or breaks a rule; lists every problem.</exception>
    public static SizeList LoadSizes(IContentSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var problems = new List<string>();
        if (TryRead<SizeList>(source, SizesFile, problems, out var sizes))
        {
            Check(sizes, problems);
        }

        Throw(problems);
        return sizes!;
    }

    /// <summary>Loads and checks the kit, and one size's placed models and views.</summary>
    /// <param name="source">The world folder, e.g. res://world/.</param>
    /// <param name="size">The size to build.</param>
    /// <returns>The kit.</returns>
    /// <exception cref="InvalidDataException">A file is missing, malformed or breaks a rule; lists every problem.</exception>
    public static Kit Load(IContentSource source, SizeRule size)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(size);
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
        if (TryRead<PlacementList>(source, size.Placements, problems, out var placements))
        {
            Check(size.Placements, placements, modelIds, models is not null, problems);
        }

        var placementIds = placements is null ? [] : placements.Placements.Select(p => p.Id).ToHashSet(StringComparer.Ordinal);
        if (TryRead<ShotList>(source, size.Shots, problems, out var shots))
        {
            Check(size, shots, placementIds, placements is not null, problems);
        }

        var country = LoadCountry(source, size, problems);

        // No problems means every file was read.
        Throw(problems);
        return new Kit(buildings!, streets!, models!, placements!, shots!, country);
    }

    /// <summary>Loads and checks what the world needs to show a feed's deliveries.</summary>
    /// <param name="source">The world folder, e.g. res://world/.</param>
    /// <param name="models">The kit's models, for the liveries.</param>
    /// <returns>The rules.</returns>
    /// <exception cref="InvalidDataException">The file is missing, malformed or breaks a rule; lists every problem.</exception>
    public static DeliveryRules LoadDeliveries(IContentSource source, ModelList models)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(models);
        var problems = new List<string>();
        if (TryRead<DeliveryRules>(source, DeliveriesFile, problems, out var rules))
        {
            foreach (var (livery, model) in rules.Liveries)
            {
                Require(models.Models.Any(m => m.Id == model), $"{DeliveriesFile}: livery '{livery}': no model '{model}' in {ModelsFile}", problems);
            }

            foreach (var dock in rules.Docks)
            {
                Require(dock.Way.Count >= 2 && dock.Way.All(p => p.Count == 2), $"{DeliveriesFile}: dock at '{dock.Lot}': way needs at least two points of two numbers", problems);
            }

            foreach (var store in rules.Stores)
            {
                var at = $"{DeliveriesFile}: store '{store.Lot}' on map '{store.Map}'";
                var behind = store.Kind is DeliveryPointKind.BackDoor or DeliveryPointKind.LoadingArea;
                Require(store.Kind != DeliveryPointKind.None, $"{at}: needs a kind", problems);
                Require(store.Van.Count == (behind ? 2 : 0), $"{at}: van, of two numbers, goes with a back door or a loading area, and only with those", problems);
                Require(store.Kind == DeliveryPointKind.LoadingArea == store.Docks.Count > 0, $"{at}: docks go with a loading area, and only with that", problems);
                Require(Math.Abs(store.Facing) <= 90, $"{at}: facing must be -90–90°", problems);
            }

            Unique(DeliveriesFile, "dock at lot", rules.Docks.Select(d => $"{d.Map}/{d.Lot}"), problems);
            Unique(DeliveriesFile, "store on lot", rules.Stores.Select(s => $"{s.Map}/{s.Lot}"), problems);
        }

        Throw(problems);
        return rules!;
    }

    /// <summary>Loads and checks how much moves in the streets and how it looks.</summary>
    /// <param name="source">The world folder, e.g. res://world/.</param>
    /// <param name="models">The kit's models, for the cars.</param>
    /// <returns>The rules.</returns>
    /// <exception cref="InvalidDataException">The file is missing, malformed or breaks a rule; lists every problem.</exception>
    public static LifeRules LoadLife(IContentSource source, ModelList models)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(models);
        var problems = new List<string>();
        if (TryRead<LifeRules>(source, LifeFile, problems, out var rules))
        {
            Check(rules, models, problems);
        }

        Throw(problems);
        return rules!;
    }

    /// <summary>Loads the road types, for their maximum speeds.</summary>
    /// <param name="source">The content folder, e.g. res://content/.</param>
    /// <returns>The road types.</returns>
    /// <exception cref="InvalidDataException">The file is missing or malformed, or lacks a type.</exception>
    public static RoadTypesFile LoadRoadTypes(IContentSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var problems = new List<string>();
        if (TryRead<RoadTypesFile>(source, RoadTypesFile, problems, out var types))
        {
            foreach (var type in Enum.GetValues<RoadType>().Where(t => t != RoadType.None))
            {
                Require(types.RoadTypes.Count(t => t.Type == type && t.Speed > 0) == 1, $"{RoadTypesFile}: needs one entry with a speed for '{type}'", problems);
            }
        }

        Throw(problems);
        return types!;
    }

    /// <summary>Loads and checks a film.</summary>
    /// <param name="source">The world folder, e.g. res://world/.</param>
    /// <param name="id">The film's id.</param>
    /// <returns>The film.</returns>
    /// <exception cref="InvalidDataException">The file is missing, malformed or breaks a rule; lists every problem.</exception>
    public static FilmRule LoadFilm(IContentSource source, string id)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        var problems = new List<string>();
        var file = $"{FilmsFolder}/{id}.json";
        if (TryRead<FilmRule>(source, file, problems, out var film))
        {
            Require(film.Id == id, $"{file}: id '{film.Id}' doesn't match the file name", problems);
            Require(film.Name.Length > 0, $"{file}: name is empty", problems);
            Require(film.Takes.Count > 0, $"{file}: takes is empty", problems);
            foreach (var take in film.Takes)
            {
                Check($"{file}: take '{take.Id}'", take, problems);
            }

            Unique(file, "take id", film.Takes.Select(t => t.Id), problems);
        }

        Throw(problems);
        return film!;
    }

    private static void Check(LifeRules rules, ModelList models, List<string> problems)
    {
        const string file = LifeFile;
        foreach (var (name, amounts, most) in new[] { ("density", rules.Density, 1.0), ("bicyclesPerKm", rules.BicyclesPerKm, 500), ("walkersPerKm", rules.WalkersPerKm, 1000) })
        {
            foreach (var type in Enum.GetValues<RoadType>())
            {
                Require(amounts.ContainsKey(type) == (type != RoadType.None), $"{file}: {name} needs every road type and no 'none' ('{type}')", problems);
            }

            Require(amounts.Values.All(v => v >= 0 && v <= most), $"{file}: {name} must be 0–{most}", problems);
        }

        Require(rules.JamSpacing is >= 5 and <= 20, $"{file}: jamSpacing must be 5–20 m", problems);
        foreach (var (name, range, least, most) in new[] { ("carPace", rules.CarPace, 0.3, 1.0), ("cyclingSpeed", rules.CyclingSpeed, 5, 30), ("walkingSpeed", rules.WalkingSpeed, 1, 8) })
        {
            Require(range.Count == 2 && range[0] <= range[1] && range[0] >= least && range[1] <= most, $"{file}: {name} must be [from, to] within {least}–{most}", problems);
        }

        Require(rules.CoupleChance is >= 0 and <= 1, $"{file}: coupleChance is a chance, 0–1", problems);
        Require(rules.Cars.Count > 0, $"{file}: cars is empty", problems);
        foreach (var car in rules.Cars)
        {
            var at = $"{file}: car '{car.Model}'";
            Require(models.Models.Any(m => m.Id == car.Model), $"{at}: no such model in {ModelsFile}", problems);
            Require(car.Weight > 0, $"{at}: weight must be positive", problems);
            Require(car.Length is > 2 and < 7 && car.Width is > 1 and < 2.5 && car.WheelBase > 1 && car.WheelBase < car.Length, $"{at}: length must be 2–7 m, width 1–2.5 m and wheelBase shorter than the length", problems);
            Colours(at + ": paints", car.Paints, problems);
        }

        Unique(file, "car model", rules.Cars.Select(c => c.Model), problems);
        foreach (var (name, colours) in new[] { ("coats", rules.Coats), ("trousers", rules.Trousers), ("hair", rules.Hair), ("skin", rules.Skin), ("bicycles", rules.Bicycles) })
        {
            Colours($"{file}: {name}", colours, problems);
        }
    }

    private static void Check(string at, TakeRule take, List<string> problems)
    {
        var placed = take.Camera is TakeCamera.Standing or TakeCamera.Place;
        Require(IsId(take.Id), $"{at}: id must be lowercase letters, digits and hyphens", problems);
        Require(take.From != TakeMoment.None && take.Camera != TakeCamera.None, $"{at}: needs from and camera", problems);
        Require(take.From == TakeMoment.Passing == take.Segment.Length > 0, $"{at}: a segment goes with from passing, and only with that", problems);
        Require(placed == take.PlaceSegment.Length > 0, $"{at}: a placeSegment goes with a camera that is standing or at a place, and only with those", problems);
        Require(take.At is >= 0 and <= 1 && take.PlaceAt is >= 0 and <= 1, $"{at}: at and placeAt must be 0–1", problems);
        Require(take.Seconds is > 0 and <= 600, $"{at}: seconds must be 0–600", problems);
        Require(take.Looks.Count > 0, $"{at}: looks is empty", problems);
        if (take.Camera != TakeCamera.Standing)
        {
            Require(take.Looks.All(l => l.Pitch is > 2 and <= 90 && l.Distance > 1), $"{at}: every look needs a pitch of 2–90° and a distance", problems);
        }
    }

    private static void Throw(List<string> problems)
    {
        if (problems.Count > 0)
        {
            throw new InvalidDataException("The world's rules have problems:\n  " + string.Join("\n  ", problems));
        }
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
        Require(rules.Brand.Font.StartsWith("res://", StringComparison.Ordinal), $"{file}: brand.font must be a res:// path", problems);
        Require(rules.Lots.Count > 0, $"{file}: lots is empty", problems);
        Require(rules.Lots.Any(l => l.Kind == LotKind.Terrace) && rules.Lots.Any(l => l.Kind == LotKind.CanalHouse), $"{file}: back houses and landmarks need the lot kinds terrace and canalHouse", problems);
        var courts = rules.Courts;
        Require(courts.YardDepth.IsValid(1, 40) && courts.AnnexDepth.IsValid(1, 40) && courts.BackHouseDepth.IsValid(3, 40), $"{file}: courts depths must be [min, max] within 1–40 m", problems);
        Require(courts.AnnexChance is >= 0 and <= 1 && courts.BackHouseChance is >= 0 and <= 1, $"{file}: courts chances must be 0–1", problems);
        Require(courts.Rows is >= 0 and <= 10, $"{file}: courts.rows must be 0–10", problems);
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
            foreach (var (name, chance) in new[] { ("hoistBeam", lot.HoistBeam), ("dormers", lot.Dormers), ("awnings", lot.Awnings), ("shutters", lot.Shutters), ("windowBoxes", lot.WindowBoxes), ("sideWindows", lot.SideWindows) })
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
        Require(furniture.GardenTreeChance is >= 0 and <= 1 && furniture.ParkTreeChance is >= 0 and <= 1, $"{file}: furniture chances must be 0–1", problems);
        Colours(file, [rules.Pavement, rules.Meadow, rules.BikeLane.Colour, rules.Marking.Colour, rules.Kerb.Colour, rules.Water.Wall, rules.Water.Coping, rules.Bridge.Brick, rules.Bridge.Stone, rules.Gate.Brick, rules.Gate.Stone, rules.Gate.Roof, furniture.Trunk, furniture.Lamp, furniture.Bollard], problems);
        Colours(file + ": areas", rules.Areas.Values.ToList(), problems);
        Require(furniture.TreeHeight.IsValid(2, 30) && furniture.CrownRadius.IsValid(0.5, 10) && furniture.GardenTreeScale is > 0.2 and <= 1.5, $"{file}: tree sizes out of range", problems);
        Colours(file + ": furniture.treeGreens", furniture.TreeGreens, problems);
        Colours(file + ": furniture.treeAccents", furniture.TreeAccents, problems);
        Colours(file + ": furniture.conifer", [furniture.Conifer], problems);
        Require(furniture.BushSpacing > 1 && furniture.BushChance is >= 0 and <= 1 && furniture.AccentChance is >= 0 and <= 1 && furniture.ConiferChance is >= 0 and <= 1, $"{file}: furniture chances must be 0–1", problems);
        var dressing = rules.Dressing;
        Require(dressing.BoatSpacing > 5 && dressing.BicycleSpacing > 1 && dressing.BenchSpacing > 3, $"{file}: dressing spacings must be positive", problems);
        Colours(file + ": dressing", [dressing.Lawn, dressing.ParkPath], problems);
        Require(dressing.GardenDepth is >= 0 and <= 60, $"{file}: dressing.gardenDepth must be 0–60 m", problems);
        foreach (var (name, chance) in new[] { ("boatChance", dressing.BoatChance), ("houseBoatChance", dressing.HouseBoatChance), ("bicycleChance", dressing.BicycleChance), ("stallChance", dressing.StallChance), ("parkedChance", dressing.ParkedChance), ("shedChance", dressing.ShedChance), ("vegetableChance", dressing.VegetableChance) })
        {
            Require(chance is >= 0 and <= 1, $"{file}: dressing.{name} is a chance, 0–1", problems);
        }

        foreach (var (name, colours) in new[] { ("boats", dressing.Boats), ("houseBoats", dressing.HouseBoats), ("bicycles", dressing.Bicycles), ("awnings", dressing.Awnings), ("coats", dressing.Coats), ("hedges", dressing.Hedges), ("flowers", dressing.Flowers) })
        {
            Colours($"{file}: dressing.{name}", colours, problems);
        }

        var fields = rules.Fields;
        Require(fields.Width > 5 && fields.Length > 5 && fields.Ditch > 0 && fields.Ditch < fields.Width / 2, $"{file}: fields need a width, a length and a ditch narrower than half the width", problems);
        Require(fields.Reach is >= 0 and <= 2000, $"{file}: fields.reach must be 0–2000 m", problems);
        foreach (var (name, chance) in new[] { ("grassChance", fields.GrassChance), ("cowChance", fields.CowChance), ("farmChance", fields.FarmChance), ("treeRowChance", fields.TreeRowChance) })
        {
            Require(chance is >= 0 and <= 1, $"{file}: fields.{name} is a chance, 0–1", problems);
        }

        Colours(file + ": fields.ditchColour", [fields.DitchColour], problems);
        Colours(file + ": fields.grass", fields.Grass, problems);
        Colours(file + ": fields.crops", fields.Crops, problems);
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

    private static void Check(SizeList list, List<string> problems)
    {
        var file = SizesFile;
        Require(list.Sizes.Any(s => s.Id == list.Default), $"{file}: default '{list.Default}' is not one of the sizes", problems);
        foreach (var size in list.Sizes)
        {
            var at = $"{file}: size '{size.Id}'";
            Require(IsId(size.Id), $"{at}: id must be lowercase letters, digits and hyphens", problems);
            Require(size.Name.Length > 0, $"{at}: name is empty", problems);
            Require(size.From != SizeMap.None, $"{at}: from must be game or demo", problems);
            Require(IsId(size.Map) && IsId(size.Area), $"{at}: map and area must be ids", problems);
            Require(size.Margin is >= 0 and <= 1000 && size.FieldClearance is >= 0 and <= 1000, $"{at}: margin and fieldClearance must be 0–1000 m", problems);
            Require(size.MeadowTreeChance is >= 0 and <= 1, $"{at}: meadowTreeChance must be 0–1", problems);
            Require(!size.Floors.ContainsKey(LotKind.None) && size.Floors.Values.All(f => f.IsValid(1, 30)), $"{at}: floors must be [min, max] within 1–30 by lot kind", problems);
            Require(size.Film.Length == 0 || IsId(size.Film), $"{at}: film must be an id", problems);
            Require(size.Placements.Length > 0 && size.Shots.Length > 0, $"{at}: needs a placements and a shots file", problems);
            foreach (var landmark in size.Landmarks)
            {
                Require(IsId(landmark.Id) && landmark.Kind != LandmarkKind.None && landmark.Lot.Length > 0, $"{at}: landmark '{landmark.Id}' needs an id, a kind and a lot", problems);
                Require(landmark.At is >= 0 and <= 1 && landmark.Width is > 0 and <= 200, $"{at}: landmark '{landmark.Id}': at must be 0–1 and width 0–200 m", problems);
                Require(landmark.Scale is >= 0.2 and <= 3 && (landmark.Scale == 1 || landmark.Kind == LandmarkKind.Church), $"{at}: landmark '{landmark.Id}': scale must be 0.2–3, and is for churches only", problems);
            }

            Unique(file, $"landmark id in size '{size.Id}'", size.Landmarks.Select(l => l.Id), problems);
        }

        Unique(file, "size id", list.Sizes.Select(s => s.Id), problems);
    }

    private static void Check(string file, PlacementList list, HashSet<string> models, bool checkModels, List<string> problems)
    {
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

    private static void Check(SizeRule size, ShotList list, HashSet<string> placements, bool checkPlacements, List<string> problems)
    {
        var file = size.Shots;
        Require(list.Shots.Count > 0, $"{file}: shots is empty", problems);
        foreach (var shot in list.Shots)
        {
            var targets = new[] { shot.Site, shot.Area, shot.Segment, shot.Placement }.Count(t => t.Length > 0);
            Require(IsId(shot.Id), $"{file}: shot id '{shot.Id}' must be lowercase letters, digits and hyphens", problems);
            Require(targets == 1, $"{file}: shot '{shot.Id}' needs exactly one of site, area, segment and placement", problems);
            Require(shot.Placement.Length == 0 || !checkPlacements || placements.Contains(shot.Placement), $"{file}: shot '{shot.Id}' looks at placement '{shot.Placement}', which {size.Placements} lacks", problems);
            Require(shot.Pitch is > 5 and <= 90, $"{file}: shot '{shot.Id}' pitch must be 5–90°", problems);
            Require(shot.Distance > 1, $"{file}: shot '{shot.Id}' distance must be positive", problems);
            Require(shot.At is >= 0 and <= 1, $"{file}: shot '{shot.Id}' at must be 0–1", problems);
        }

        Unique(file, "shot id", list.Shots.Select(s => s.Id), problems);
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
