using GemberMarket.Core.Commands;
using GemberMarket.Core.Content;
using GemberMarket.Core.Events;
using GemberMarket.Core.Game;
using GemberMarket.Core.Traffic;

namespace GemberMarket.Core.Tests;

/// <summary>
/// The real content, and variants of it for one test: a scenario <c>test</c> made from Baseline (two ambient stores, one
/// van, Tom), with the changes a test needs.
/// </summary>
internal static class TestGame
{
    public const string TestScenario = "test";

    private static readonly Lazy<GameContent> RealContent = new(() => GameContentLoader.Load(new DirectoryContentSource(RepoPaths.GameContent)));

    public static GameContent Content => RealContent.Value;

    /// <summary>Content with a test scenario made from Baseline.</summary>
    public static GameContent With(Func<ScenarioFile, ScenarioFile> change) => With(Content, change);

    public static GameContent With(GameContent content, Func<ScenarioFile, ScenarioFile> change)
    {
        var test = change(content.Scenario("baseline")) with { Id = TestScenario };
        return content with { Scenarios = [.. content.Scenarios.Where(s => s.Id != TestScenario), test] };
    }

    public static GameContent Baseline => With(s => s);

    /// <summary>
    /// Baseline with the Megamall in place of Noordijk, as Baseline was before Q35: Gerrit the over-orderer, a big
    /// backroom and an early slot a few minutes from the depot, and the depot stocked for it. For the store rules.
    /// </summary>
    public static GameContent Megamall => With(s => s with
    {
        Stores = ["oosterwijk", "megamall"],
        DepotStock =
        [
            new LineCases { Line = "cola", Cases = 180 },
            new LineCases { Line = "crisps", Cases = 108 },
            new LineCases { Line = "toilet-paper", Cases = 54 },
        ],
    });

    public static GameContent Numbers(this GameContent content, Func<BalanceFile, BalanceFile> change) =>
        content with { Traffic = content.Traffic with { Balance = change(content.Balance) } };

    public static GameContent Store(this GameContent content, string id, Func<StoreEntry, StoreEntry> change) =>
        content with { Stores = content.Stores with { Stores = content.Stores.Stores.Select(s => s.Id == id ? change(s) : s).ToArray() } };

    public static GameContent Line(this GameContent content, string id, Func<LineEntry, LineEntry> change) =>
        content with { Lines = content.Lines with { Lines = content.Lines.Lines.Select(l => l.Id == id ? change(l) : l).ToArray() } };

    public static GameSession Start(this GameContent content, ulong seed = 1) => GameSession.Start(content, TestScenario, seed);

    /// <summary>An accident on a segment on day 1.</summary>
    public static ScenarioIncident Accident(string segment, string start, string end) => new()
    {
        Id = "crash",
        Kind = IncidentKind.Accident,
        Day = 1,
        Start = ClockTime.Parse(start),
        End = ClockTime.Parse(end),
        Segments = [segment],
    };

    public static int At(string time, int day = 0) => GameTime.At(day, ClockTime.Parse(time));

    public static CommandResult Ok(this GameSession session, GameCommand command)
    {
        var result = session.Handle(command);
        Assert.True(result.Accepted, string.Join("; ", result.Rejections.Select(r => $"{r.Reason}: {r.Text}")));
        return result;
    }

    public static IReadOnlyList<RejectReason> Refused(this GameSession session, GameCommand command)
    {
        var before = session.Events.Count;
        var result = session.Handle(command);
        Assert.False(result.Accepted);
        Assert.Equal(before, session.Events.Count);
        return result.Rejections.Select(r => r.Reason).ToList();
    }

    /// <summary>Creates a trip with its stops and loads; returns its id.</summary>
    public static string Trip(this GameSession session, string depart, params (string Store, (string Line, int Cases)[] Loads)[] stops) =>
        session.Trip("van-1", "tom", depart, stops);

    public static string Trip(
        this GameSession session, string vehicle, string driver, string depart, params (string Store, (string Line, int Cases)[] Loads)[] stops)
    {
        var created = session.Ok(new CreateTrip { Vehicle = vehicle, Driver = driver, Depart = ClockTime.Parse(depart) });
        var trip = created.Events.Single(e => e.Kind == EventKind.TripCreated).Trip;
        for (var i = 0; i < stops.Length; i++)
        {
            session.Ok(new AddStop { Trip = trip, Store = stops[i].Store, Index = i });
            foreach (var (line, cases) in stops[i].Loads)
            {
                session.Ok(new SetLoad { Trip = trip, Stop = i, Line = line, Cases = cases });
            }
        }

        return trip;
    }

    /// <summary>Today's whole order for a store, every line.</summary>
    public static (string Line, int Cases)[] Due(this GameSession session, string store) =>
        session.Scenario.Lines.Select(l => (l, session.DueToday(store, l))).Where(x => x.Item2 > 0).ToArray();

    /// <summary>Starts the day, runs it until every trip is back past any pause, and ends it.</summary>
    public static void PlayDay(this GameSession session)
    {
        if (session.Phase == DayPhase.Plan)
        {
            session.Ok(new StartDay());
        }

        RunUntilBack(session);
        session.Ok(new EndDay());
    }

    public static void RunUntilBack(this GameSession session)
    {
        for (var guard = 0; !session.AllTripsBack; guard++)
        {
            Assert.True(guard < 10_000, "the trips never came back");
            session.Advance(session.Now + 3600);
        }
    }

    /// <summary>Advances to a time today, past any pause.</summary>
    public static void RunTo(this GameSession session, string time)
    {
        var to = At(time, session.Day);
        for (var guard = 0; session.Now < to && guard < 10_000; guard++)
        {
            session.Advance(to);
        }
    }

    public static IReadOnlyList<GameEvent> Of(this GameSession session, EventKind kind) =>
        session.Events.Where(e => e.Kind == kind).ToList();
}
