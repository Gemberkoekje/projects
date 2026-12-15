using GemberMarket.Core.Commands;
using GemberMarket.Core.Events;
using GemberMarket.Core.Game;

namespace GemberMarket.Core.Bots;

/// <summary>
/// The naive bot (BUILD_BRIEF §9.4): one trip per vehicle, its share of the stores in list order, leaving so it reaches
/// the first store as its slot opens; it loads today's orders, ignores forecasts and traffic, never intervenes, and
/// reorders at the depot what it shipped. It plays through commands only, like a player.
/// </summary>
public static class NaiveBot
{
    /// <summary>The bot's name on the command line.</summary>
    public const string Name = "naive";

    /// <summary>Plays every remaining day of a session.</summary>
    /// <param name="session">The session, in any phase.</param>
    /// <returns>Every rejection the bot met; it carries on without the refused command.</returns>
    public static IReadOnlyList<Rejection> Play(GameSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        var refused = new List<Rejection>();
        while (session.Phase != DayPhase.Ended)
        {
            switch (session.Phase)
            {
                case DayPhase.Plan:
                    Plan(session, refused);
                    if (!Do(session, new StartDay(), refused))
                    {
                        throw new InvalidOperationException($"The naive bot's plan was refused: {refused[^1].Text}");
                    }

                    break;
                case DayPhase.Running:
                    RunDay(session);
                    Do(session, new EndDay(), refused);
                    break;
                case DayPhase.Review:
                    Do(session, new NextDay(), refused);
                    break;
                default:
                    throw new InvalidOperationException($"The session is in phase {session.Phase}.");
            }
        }

        return refused;
    }

    /// <summary>Builds today's plan.</summary>
    /// <param name="session">The session, in its plan phase.</param>
    /// <param name="refused">Collects rejections.</param>
    public static void Plan(GameSession session, List<Rejection> refused)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(refused);
        var content = session.Content;
        var scenario = session.Scenario;
        var count = Math.Min(scenario.Fleet.Count, scenario.Drivers.Count);
        var depotLeft = scenario.Lines.ToDictionary(l => l, session.DepotStock, StringComparer.Ordinal);
        var shipped = scenario.Lines.ToDictionary(l => l, _ => 0, StringComparer.Ordinal);
        for (var v = 0; v < count; v++)
        {
            var stores = scenario.Stores.Skip(v * scenario.Stores.Count / count).Take(((v + 1) * scenario.Stores.Count / count) - (v * scenario.Stores.Count / count)).ToList();
            if (stores.Count == 0)
            {
                continue;
            }

            var fleet = scenario.Fleet[v];
            var type = content.Traffic.VehicleType(fleet.Type);
            var opens = stores.Select(s => content.Store(s).Slots.Min(slot => slot.Start.Seconds)).First();
            var create = session.Handle(new CreateTrip { Vehicle = fleet.Id, Driver = scenario.Drivers[v], Depart = new ClockTime(opens) });
            if (!create.Accepted)
            {
                refused.AddRange(create.Rejections);
                continue;
            }

            var trip = create.Events.First(e => e.Kind == EventKind.TripCreated).Trip;
            var stopCages = new List<double>();
            foreach (var store in stores)
            {
                if (!Do(session, new AddStop { Trip = trip, Store = store, Index = stopCages.Count }, refused))
                {
                    continue;
                }

                var stop = stopCages.Count;
                stopCages.Add(0);
                foreach (var lineId in scenario.Lines)
                {
                    var line = content.Line(lineId);
                    if (line.Temperature != type.Temperature)
                    {
                        continue;
                    }

                    var cases = Math.Min(session.DueToday(store, lineId), depotLeft[lineId]);
                    while (cases > 0 && Cages(stopCages, stop, stopCages[stop] + ((double)cases / line.CasesPerCage)) > type.Cages)
                    {
                        cases--;
                    }

                    if (cases > 0 && Do(session, new SetLoad { Trip = trip, Stop = stop, Line = lineId, Cases = cases }, refused))
                    {
                        stopCages[stop] += (double)cases / line.CasesPerCage;
                        depotLeft[lineId] -= cases;
                        shipped[lineId] += cases;
                    }
                }
            }

            // Leave once loaded, not before the plan time allows the loading.
            var loading = (int)Math.Round(Cages(stopCages, -1, 0) * content.Balance.Operations.LoadMinutesPerCage * 60);
            var depart = Math.Max(opens, content.Balance.Clock.PlanTime.Seconds + loading);
            if (depart != opens)
            {
                Do(session, new SetDeparture { Trip = trip, Depart = new ClockTime(depart) }, refused);
            }
        }

        foreach (var (line, cases) in shipped)
        {
            if (cases > 0)
            {
                Do(session, new OrderDepotStock { Line = line, Cases = cases }, refused);
            }
        }
    }

    // Runs the clock until every trip is back, past any auto-pause.
    private static void RunDay(GameSession session)
    {
        while (!session.AllTripsBack)
        {
            var before = session.Now;
            var result = session.Advance(session.Now + 3600);
            if (!result.Paused && result.Time == before)
            {
                throw new InvalidOperationException($"The clock stopped at {GameTime.Format(before)} with trips still out.");
            }
        }
    }

    private static int Cages(List<double> stops, int changed, double cages) =>
        stops.Select((c, i) => (int)Math.Ceiling((i == changed ? cages : c) - 1e-9)).Sum();

    private static bool Do(GameSession session, GameCommand command, List<Rejection> refused)
    {
        var result = session.Handle(command);
        refused.AddRange(result.Rejections);
        return result.Accepted;
    }
}
