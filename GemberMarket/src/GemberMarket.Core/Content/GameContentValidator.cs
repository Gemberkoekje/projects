using GemberMarket.Core.Fleet;
using GemberMarket.Core.Game;
using GemberMarket.Core.Goods;
using GemberMarket.Core.Map;
using GemberMarket.Core.Routing;
using GemberMarket.Core.Stores;
using GemberMarket.Core.Text;
using GemberMarket.Core.Traffic;

namespace GemberMarket.Core.Content;

/// <summary>
/// The checks on the day simulation's content (BUILD_BRIEF §9.3): ids, references between files, the balance's
/// new sections, text templates, and per scenario that every store can be reached by its fleet and every line it
/// sells can be carried.
/// </summary>
internal sealed class GameContentValidator
{
    private const double MaximumDemandFactor = 10;
    private readonly GameContent content;
    private readonly List<ContentProblem> problems = [];

    private GameContentValidator(GameContent content)
    {
        this.content = content;
    }

    /// <summary>Every problem in the content.</summary>
    public static List<ContentProblem> Validate(GameContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        var validator = new GameContentValidator(content);
        validator.CheckLines();
        validator.CheckOwners();
        validator.CheckStores();
        validator.CheckBalance();
        validator.CheckFleetAndDrivers();
        validator.CheckTexts();
        foreach (var scenario in content.Scenarios)
        {
            validator.CheckScenario(scenario);
        }

        return validator.problems;
    }

    private BalanceFile Balance => content.Balance;

    private void CheckLines()
    {
        const string file = GameContentLoader.LinesPath;
        var ids = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < content.Lines.Lines.Count; i++)
        {
            var line = content.Lines.Lines[i];
            var path = $"$.lines[{i}]";
            CheckId(file, $"{path}.id", line.Id, ids, "line");
            NotEmpty(file, $"{path}.name", line.Name);
            if (line.Temperature == TemperatureClass.None)
            {
                Error(file, $"{path}.temperature", "temperature is not set");
            }

            if (line.CasesPerCage < 1)
            {
                Error(file, $"{path}.casesPerCage", "a roll cage holds at least one case");
            }

            if (line.PurchasePrice <= 0 || line.WholesalePrice <= 0)
            {
                Error(file, $"{path}.purchasePrice", "prices are above zero");
            }
            else if (line.WholesalePrice < line.PurchasePrice)
            {
                Warning(file, $"{path}.wholesalePrice", "the chain loses money on every case: wholesale is below purchase");
            }

            if (line.LeadDays < 0 || line.LeadDays > 14)
            {
                Error(file, $"{path}.leadDays", "lead time is 0 to 14 days");
            }

            if (line.ShelfLifeDays < 0 || (line.Temperature == TemperatureClass.Chilled && line.ShelfLifeDays == 0))
            {
                Error(file, $"{path}.shelfLifeDays", "chilled goods have a shelf life of at least a day; 0 means they keep");
            }
        }
    }

    private void CheckOwners()
    {
        const string file = GameContentLoader.OwnersPath;
        var ids = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < content.Owners.Owners.Count; i++)
        {
            var owner = content.Owners.Owners[i];
            var path = $"$.owners[{i}]";
            CheckId(file, $"{path}.id", owner.Id, ids, "owner");
            NotEmpty(file, $"{path}.name", owner.Name);
            if (owner.Personality == OwnerPersonality.None)
            {
                Error(file, $"{path}.personality", "personality is not set");
            }

            Meter(file, $"{path}.goodwill", owner.Goodwill);
            Meter(file, $"{path}.credibility", owner.Credibility);
        }
    }

    private void CheckStores()
    {
        const string file = GameContentLoader.StoresPath;
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var lineIds = content.Lines.Lines.Select(l => l.Id).ToHashSet(StringComparer.Ordinal);
        var sites = content.Map.File.Sites.Where(s => s.Kind == SiteKind.Store).ToDictionary(s => s.Id, StringComparer.Ordinal);
        for (var i = 0; i < content.Stores.Stores.Count; i++)
        {
            var store = content.Stores.Stores[i];
            var path = $"$.stores[{i}]";
            CheckId(file, $"{path}.id", store.Id, ids, "store");
            if (!sites.ContainsKey(store.Id))
            {
                Error(file, $"{path}.id", $"the map has no store site '{store.Id}'");
            }

            if (!content.Owners.Owners.Any(o => o.Id == store.Owner))
            {
                Error(file, $"{path}.owner", $"no owner '{store.Owner}'");
            }

            if (store.Location == StoreLocation.None)
            {
                Error(file, $"{path}.location", "location is not set");
            }

            if (store.Slots.Count == 0)
            {
                Error(file, $"{path}.slots", "a store has at least one delivery slot");
            }

            for (var s = 0; s < store.Slots.Count; s++)
            {
                var slot = store.Slots[s];
                if (slot.WrapsMidnight)
                {
                    Error(file, $"{path}.slots[{s}]", "a slot can't run past midnight (night deliveries are out of the MVP, Q14)");
                }
                else if (!store.Receiving.Contains(slot.Start.Seconds) || !store.Receiving.Contains(slot.End.Seconds - 1))
                {
                    Warning(file, $"{path}.slots[{s}]", "part of the slot is outside the receiving hours, so deliveries then are refused");
                }

                if (s > 0 && slot.Start.Seconds < store.Slots[s - 1].End.Seconds)
                {
                    Error(file, $"{path}.slots[{s}]", "slots are in order and don't overlap");
                }
            }

            if (store.Open.WrapsMidnight || store.Receiving.WrapsMidnight)
            {
                Error(file, $"{path}.open", "opening and receiving hours end before midnight");
            }
            else if (store.Open.End.Seconds > Balance.Clock.DayEnd.Seconds)
            {
                Error(file, $"{path}.open", $"the store closes after the day ends ({Balance.Clock.DayEnd})");
            }
            else if (DayProfileWeight(store.Open) <= 0)
            {
                Error(file, $"{path}.open", "the day profile is zero all through the opening hours, so the store would sell nothing");
            }

            if (store.Room.Ambient < 0 || store.Room.Chilled < 0)
            {
                Error(file, $"{path}.room", "room is at least zero");
            }

            var demandLines = new HashSet<string>(StringComparer.Ordinal);
            for (var d = 0; d < store.Demand.Count; d++)
            {
                var demand = store.Demand[d];
                if (!lineIds.Contains(demand.Line))
                {
                    Error(file, $"{path}.demand[{d}].line", $"no line '{demand.Line}'");
                }
                else if (!demandLines.Add(demand.Line))
                {
                    Error(file, $"{path}.demand[{d}].line", $"{demand.Line} is listed twice");
                }

                if (demand.CasesPerDay < 0)
                {
                    Error(file, $"{path}.demand[{d}].casesPerDay", "demand is at least zero");
                }
            }
        }

        foreach (var site in sites.Keys.Where(s => !ids.Contains(s)))
        {
            Warning(file, "$.stores", $"the map's store site '{site}' has no store");
        }
    }

    private void CheckBalance()
    {
        const string file = TrafficContentLoader.BalancePath;
        var clock = Balance.Clock;
        if (clock.PlanTime.Seconds >= clock.DayEnd.Seconds || clock.DayEnd.Seconds > ClockTime.SecondsPerDay)
        {
            Error(file, "$.clock", "the plan time comes before the day's end, which is at most 24:00");
        }

        var demand = Balance.Demand;
        if (demand.WeekdayFactors.Count != 7 || demand.WeekdayFactors.Any(f => f <= 0 || f > MaximumDemandFactor))
        {
            Error(file, "$.demand.weekdayFactors", $"seven factors, Monday first, each above 0 and at most {MaximumDemandFactor}");
        }

        CheckDayProfile(file, demand.DayProfile);
        if (demand.Noise < 0 || demand.Noise >= 1)
        {
            Error(file, "$.demand.noise", "noise is at least 0 and below 1");
        }

        if (demand.ExtraStockCapDays < 0)
        {
            Error(file, "$.demand.extraStockCapDays", "the cap is at least zero");
        }

        var orders = Balance.Orders;
        if (orders.TargetDays <= 0)
        {
            Error(file, "$.orders.targetDays", "owners aim for more than zero days of stock");
        }

        foreach (var personality in Enum.GetValues<OwnerPersonality>().Where(p => p != OwnerPersonality.None))
        {
            var count = orders.Personalities.Count(p => p.Personality == personality);
            if (count != 1)
            {
                Error(file, "$.orders.personalities", $"{personality} needs exactly one entry, not {count}");
            }
        }

        for (var i = 0; i < orders.Personalities.Count; i++)
        {
            var entry = orders.Personalities[i];
            if (entry.Personality == OwnerPersonality.None || entry.ForecastFactor <= 0 || entry.GoodwillFactor < 0)
            {
                Error(file, $"$.orders.personalities[{i}]", "a personality is set, its forecast factor above 0 and its goodwill factor at least 0");
            }
        }

        var operations = Balance.Operations;
        if (operations.LoadMinutesPerCage < 0 || operations.UnloadMinutesPerCage < 0 || operations.ChargeKmPerHour <= 0
            || operations.KnownStoreUnloadFactor <= 0 || operations.KnownStoreUnloadFactor > 1 || operations.MinDelayCauseSeconds < 0)
        {
            Error(
                file,
                "$.operations",
                "handling times and the smallest delay cause are at least 0, charging above 0, and knowing a store speeds unloading by a factor in (0, 1]");
        }

        if (operations.DepotStockArrivesAt.Seconds >= clock.PlanTime.Seconds)
        {
            Error(file, "$.operations.depotStockArrivesAt", "depot stock arrives before the plan time, so the day's plan can use it");
        }

        var staff = Balance.Staff;
        if (staff.MaxDrivingHours <= 0 || staff.BreakAfterHours <= 0 || staff.BreakMinutes < 0 || staff.GuaranteedHours < 0
            || staff.WagePerHour < 0 || staff.OvertimeFactor < 1)
        {
            Error(file, "$.staff", "driving limits above 0, breaks and wages at least 0, overtime at least 1 × the wage");
        }

        Meter(file, "$.staff.startTrust", staff.StartTrust);
        var fatigue = staff.Fatigue;
        if (fatigue.EarlyStart < 0 || fatigue.ConsecutiveEarlyStart < 0 || fatigue.PerHourOver < 0 || fatigue.Rest < 0
            || fatigue.DayOff < 0 || fatigue.SlowFactor < 1 || fatigue.LongShiftAfterHours <= 0)
        {
            Error(file, "$.staff.fatigue", "fatigue steps are at least 0 and tired drivers are not faster");
        }

        Meter(file, "$.staff.fatigue.slowAbove", fatigue.SlowAbove);
        foreach (var power in Enum.GetValues<PowerType>().Where(p => p != PowerType.None))
        {
            if (Balance.Money.PerKm.Count(p => p.Power == power) != 1)
            {
                Error(file, "$.money.perKm", $"{power} needs exactly one cost per km");
            }
        }

        if (Balance.Money.PerKm.Any(p => p.Cost < 0) || Balance.Money.HoldingPerCaseDay < 0)
        {
            Error(file, "$.money", "costs are at least zero");
        }

        var goodwill = Balance.Goodwill;
        double[] steps =
        [
            goodwill.SlotMissed, goodwill.PerMinuteLate, goodwill.MaxPerMiss, goodwill.ShortPerCase, goodwill.EmptyShelfPerHour,
            goodwill.WastePerCase, goodwill.MadeRoomPerCase, goodwill.OnTime,
        ];
        if (steps.Any(s => s < 0))
        {
            Error(file, "$.goodwill", "goodwill steps are at least zero; losses are subtracted");
        }
    }

    private void CheckDayProfile(string file, IReadOnlyList<CurvePoint> points)
    {
        const string path = "$.demand.dayProfile";
        if (points.Count < 2 || points[0].At != ClockTime.Midnight || points[^1].At != ClockTime.EndOfDay)
        {
            Error(file, path, "the day profile runs from 00:00 to 24:00");
            return;
        }

        for (var p = 0; p < points.Count; p++)
        {
            if (p > 0 && points[p].At.Seconds <= points[p - 1].At.Seconds)
            {
                Error(file, $"{path}[{p}].at", "times go up");
            }

            if (points[p].Factor < 0)
            {
                Error(file, $"{path}[{p}].factor", "the profile is at least zero");
            }
        }
    }

    private void CheckFleetAndDrivers()
    {
        var vehicleTypes = content.Traffic.VehicleTypes.VehicleTypes;
        for (var i = 0; i < vehicleTypes.Count; i++)
        {
            var type = vehicleTypes[i];
            var path = $"$.vehicleTypes[{i}]";
            if (type.Temperature == TemperatureClass.None)
            {
                Error(TrafficContentLoader.VehicleTypesPath, $"{path}.temperature", "temperature is not set");
            }

            if (type.Cages < 1)
            {
                Error(TrafficContentLoader.VehicleTypesPath, $"{path}.cages", "a vehicle holds at least one roll cage");
            }

            if (type.RangeKm < 0 || (type.Power == PowerType.Electric && type.RangeKm == 0))
            {
                Error(TrafficContentLoader.VehicleTypesPath, $"{path}.rangeKm", "an electric vehicle has a range above 0 km");
            }

            if (type.DayRate < 0)
            {
                Error(TrafficContentLoader.VehicleTypesPath, $"{path}.dayRate", "the day rate is at least zero");
            }
        }

        var stores = content.Stores.Stores.Select(s => s.Id).ToHashSet(StringComparer.Ordinal);
        var drivers = content.Traffic.Drivers.Drivers;
        for (var i = 0; i < drivers.Count; i++)
        {
            for (var s = 0; s < drivers[i].KnownStores.Count; s++)
            {
                if (!stores.Contains(drivers[i].KnownStores[s]))
                {
                    Error(TrafficContentLoader.DriversPath, $"$.drivers[{i}].knownStores[{s}]", $"no store '{drivers[i].KnownStores[s]}'");
                }
            }
        }
    }

    private void CheckTexts()
    {
        CheckTemplates(GameContentLoader.CauseTextsPath, content.CauseTexts, GameTextKeys.CauseKeys, GameTextKeys.CauseTokens);
        CheckTemplates(GameContentLoader.EventTextsPath, content.EventTexts, GameTextKeys.EventKeys, GameTextKeys.EventTokens);
        CheckTemplates(GameContentLoader.RejectionTextsPath, content.RejectionTexts, GameTextKeys.RejectionKeys, GameTextKeys.RejectionTokens);
        CheckTemplates(GameContentLoader.UiTextsPath, content.UiTexts, UiTextKeys.All, UiTextKeys.Tokens);
    }

    private void CheckTemplates(string file, TemplatesFile templates, IReadOnlyList<string> keys, string[] tokens)
    {
        foreach (var key in keys.Where(k => !templates.Templates.ContainsKey(k)))
        {
            Error(file, "$.templates", $"'{key}' is missing");
        }

        foreach (var (key, template) in templates.Templates)
        {
            var path = $"$.templates.{key}";
            if (!keys.Contains(key))
            {
                Warning(file, path, "the game never uses this text");
            }

            if (string.IsNullOrWhiteSpace(template))
            {
                Error(file, path, "text is empty");
                continue;
            }

            foreach (var token in TextTemplate.UnknownTokens(template, tokens))
            {
                Error(file, path, $"'{{{token}}}' isn't filled here; the tokens are {string.Join(", ", tokens.Select(t => $"{{{t}}}"))}");
            }
        }
    }

    private void CheckScenario(ScenarioFile scenario)
    {
        var file = GameContentLoader.ScenarioPath(scenario.Id);
        if (!ContentReader.IsValidId(scenario.Id) || content.Scenarios.Count(s => s.Id == scenario.Id) > 1)
        {
            Error(file, "$.id", $"'{scenario.Id}' is not a valid, unique id");
        }

        if (content.Scenarios.Count(s => s.Id == scenario.Id) != 1)
        {
            return;
        }

        NotEmpty(file, "$.name", scenario.Name);
        if (scenario.Map != GameContentLoader.RegionMap)
        {
            Error(file, "$.map", $"MVP scenarios are played on '{GameContentLoader.RegionMap}'");
        }

        if (scenario.Days < 1 || scenario.Days > 28)
        {
            Error(file, "$.days", "a scenario lasts 1 to 28 days");
        }

        if (scenario.StartsOn == Weekday.None)
        {
            Error(file, "$.startsOn", "startsOn is not set");
        }

        var lines = References(file, "$.lines", scenario.Lines, content.Lines.Lines.Select(l => l.Id), "line");
        var stores = References(file, "$.stores", scenario.Stores, content.Stores.Stores.Select(s => s.Id), "store");
        var drivers = References(file, "$.drivers", scenario.Drivers, content.Traffic.Drivers.Drivers.Select(d => d.Id), "driver");
        if (lines.Count == 0 || stores.Count == 0 || drivers.Count == 0 || scenario.Fleet.Count == 0)
        {
            Error(file, "$", "a scenario has at least one line, store, driver and vehicle");
        }

        var fleetIds = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < scenario.Fleet.Count; i++)
        {
            var vehicle = scenario.Fleet[i];
            CheckId(file, $"$.fleet[{i}].id", vehicle.Id, fleetIds, "vehicle");
            NotEmpty(file, $"$.fleet[{i}].name", vehicle.Name);
            if (!content.Traffic.VehicleTypes.VehicleTypes.Any(t => t.Id == vehicle.Type))
            {
                Error(file, $"$.fleet[{i}].type", $"no vehicle type '{vehicle.Type}'");
            }
        }

        var depotLines = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < scenario.DepotStock.Count; i++)
        {
            var stock = scenario.DepotStock[i];
            if (!lines.Contains(stock.Line) || !depotLines.Add(stock.Line))
            {
                Error(file, $"$.depotStock[{i}].line", $"'{stock.Line}' isn't one of the scenario's lines, or is listed twice");
            }

            if (stock.Cases < 0)
            {
                Error(file, $"$.depotStock[{i}].cases", "stock is at least zero");
            }
        }

        if (scenario.StoreStockDays < 0 || scenario.StoreStockDays > 5)
        {
            Error(file, "$.storeStockDays", "stores start with 0 to 5 days of stock");
        }

        CheckScenarioIncidents(file, scenario);
        CheckDemandEvents(file, scenario, lines, stores);
        if (problems.Any(p => p.File == file && p.Severity == ProblemSeverity.Error))
        {
            return;
        }

        CheckFleetCovers(file, scenario, lines, stores);
    }

    private void CheckScenarioIncidents(string file, ScenarioFile scenario)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < scenario.Incidents.Count; i++)
        {
            var incident = scenario.Incidents[i];
            var path = $"$.incidents[{i}]";
            CheckId(file, $"{path}.id", incident.Id, ids, "incident");
            if (incident.Kind == IncidentKind.None)
            {
                Error(file, $"{path}.kind", "kind is not set");
            }

            if (incident.Day < 1 || incident.Day > scenario.Days)
            {
                Error(file, $"{path}.day", $"day is 1 to {scenario.Days}");
            }

            if (incident.End.Seconds <= incident.Start.Seconds)
            {
                Error(file, $"{path}.end", "an incident ends after it starts, on the same day");
            }

            if (incident.Segments.Count == 0 || (incident.Kind == IncidentKind.Accident && incident.Segments.Count != 1))
            {
                Error(file, $"{path}.segments", "an accident names one segment; other incidents at least one");
            }

            foreach (var segment in incident.Segments.Where(s => !content.Map.TryGetSegment(s, out _)))
            {
                Error(file, $"{path}.segments", $"the map has no segment '{segment}'");
            }

            var announced = incident.Kind != IncidentKind.Accident;
            if (announced && (incident.AnnouncedDay < 1 || incident.AnnouncedDay > incident.Day))
            {
                Error(file, $"{path}.announcedDay", "roadworks and events are announced on a day from 1 up to their own");
            }
            else if (!announced && incident.AnnouncedDay != 0)
            {
                Error(file, $"{path}.announcedDay", "accidents aren't announced");
            }
        }
    }

    private void CheckDemandEvents(string file, ScenarioFile scenario, HashSet<string> lines, HashSet<string> stores)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < scenario.DemandEvents.Count; i++)
        {
            var demandEvent = scenario.DemandEvents[i];
            var path = $"$.demandEvents[{i}]";
            CheckId(file, $"{path}.id", demandEvent.Id, ids, "demand event");
            NotEmpty(file, $"{path}.name", demandEvent.Name);
            if (demandEvent.Kind == DemandEventKind.None)
            {
                Error(file, $"{path}.kind", "kind is not set");
            }

            if (demandEvent.FromDay < 1 || demandEvent.ToDay < demandEvent.FromDay || demandEvent.ToDay > scenario.Days)
            {
                Error(file, $"{path}.fromDay", $"days run from 1 to {scenario.Days}, from before to");
            }

            if (demandEvent.AnnouncedDay < 0 || demandEvent.AnnouncedDay > demandEvent.ToDay)
            {
                Error(file, $"{path}.announcedDay", "announced on a day up to its last, or 0 for a surprise");
            }

            if (demandEvent.Factor <= 0 || demandEvent.Factor > MaximumDemandFactor)
            {
                Error(file, $"{path}.factor", $"the factor is above 0 and at most {MaximumDemandFactor}");
            }

            foreach (var line in demandEvent.Lines.Where(l => !lines.Contains(l)))
            {
                Error(file, $"{path}.lines", $"'{line}' isn't one of the scenario's lines");
            }

            foreach (var store in demandEvent.Stores.Where(s => !stores.Contains(s)))
            {
                Error(file, $"{path}.stores", $"'{store}' isn't one of the scenario's stores");
            }
        }
    }

    // Every temperature class the scenario sells has a vehicle, and every store can be reached legally by some
    // vehicle in the fleet at the start of its first slot, on day 1 with no incidents.
    private void CheckFleetCovers(string file, ScenarioFile scenario, HashSet<string> lines, HashSet<string> stores)
    {
        var types = scenario.Fleet.Select(f => content.Traffic.VehicleType(f.Type)).ToList();
        foreach (var temperature in lines.Select(l => content.Line(l).Temperature).Distinct())
        {
            if (!types.Any(t => t.Temperature == temperature))
            {
                Error(file, "$.fleet", $"no vehicle carries {temperature} goods");
            }
        }

        var map = content.Map;
        var model = new CurveTrafficModel(map, content.Traffic, 0, []);
        var router = new Router(new RoadGraph(map), model);
        var plan = new RoutePlan(router.Graph);
        var depot = map.File.Sites.First(s => s.Kind == SiteKind.Depot);
        map.TryGetNode(depot.Node, out var depotNode);
        var driver = content.Traffic.Driver(scenario.Drivers[0]);
        foreach (var storeId in stores.Order(StringComparer.Ordinal))
        {
            var store = content.Store(storeId);
            var site = map.File.Sites.First(s => s.Id == storeId);
            map.TryGetNode(site.Node, out var storeNode);
            var reachable = false;
            foreach (var type in types.Where(t => store.Demand.Any(d => lines.Contains(d.Line) && content.Line(d.Line).Temperature == t.Temperature)))
            {
                var profile = DriverProfile.Create(map, content.Traffic, driver, VehicleClass.Of(type));
                var arrive = GameTime.At(0, store.Slots[0].Start);
                if (router.TryPlan(depotNode, storeNode, arrive, arrive, profile, plan) && router.TryPlan(storeNode, depotNode, arrive, arrive, profile, plan))
                {
                    reachable = true;
                    break;
                }
            }

            if (!reachable)
            {
                Error(file, "$.stores", $"no vehicle in the fleet can reach {storeId} and get back at {store.Slots[0].Start}");
            }
        }
    }

    // The day profile's weight inside a window, in factor-hours.
    private double DayProfileWeight(TimeWindow window)
    {
        var points = Balance.Demand.DayProfile;
        var weight = 0.0;
        for (var t = window.Start.Seconds; t < window.End.Seconds; t += 900)
        {
            for (var p = 1; p < points.Count; p++)
            {
                if (t < points[p].At.Seconds)
                {
                    weight += Math.Max(points[p - 1].Factor, points[p].Factor);
                    break;
                }
            }
        }

        return weight;
    }

    private HashSet<string> References(string file, string path, IReadOnlyList<string> ids, IEnumerable<string> known, string what)
    {
        var knownIds = known.ToHashSet(StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < ids.Count; i++)
        {
            if (!knownIds.Contains(ids[i]))
            {
                Error(file, $"{path}[{i}]", $"no {what} '{ids[i]}'");
            }
            else if (!seen.Add(ids[i]))
            {
                Error(file, $"{path}[{i}]", $"{what} '{ids[i]}' is listed twice");
            }
        }

        return seen;
    }

    private void Meter(string file, string path, int value)
    {
        if (value < 0 || value > 100)
        {
            Error(file, path, "a meter runs from 0 to 100");
        }
    }

    private void NotEmpty(string file, string path, string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            Error(file, path, "text is empty");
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
