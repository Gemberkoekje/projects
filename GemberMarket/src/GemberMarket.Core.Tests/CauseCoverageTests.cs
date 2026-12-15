using GemberMarket.Core.Bots;
using GemberMarket.Core.Causes;
using GemberMarket.Core.Commands;
using GemberMarket.Core.Content;
using GemberMarket.Core.Events;
using GemberMarket.Core.Game;
using static GemberMarket.Core.Tests.TestGame;

namespace GemberMarket.Core.Tests;

/// <summary>Golden rule 3: every failure carries a typed cause, explained in at most two steps (BUILD_BRIEF §5.4, §10).</summary>
public sealed class CauseCoverageTests
{
    private static readonly EventKind[] NeedCauses =
    [
        EventKind.SlotMissed,
        EventKind.DeliveryRefused,
        EventKind.ShortDelivered,
        EventKind.ShelfEmptied,
        EventKind.BatchSpoiled,
        EventKind.StockThrownOut,
        EventKind.LostSales,
        EventKind.DelayAccrued,
    ];

    public static TheoryData<ulong> Seeds => [1, 2, 3, 4, 5, 6, 7, 8];

    [Theory]
    [MemberData(nameof(Seeds))]
    public void EveryFailureOfTheNaiveBotHasACause(ulong seed)
    {
        var session = Baseline.Start(seed);
        NaiveBot.Play(session);

        AssertCovered(session);
    }

    [Fact]
    public void SlotMissesAccidentsRefusalsAndSpoilageHaveCauses()
    {
        // Too late for the slot.
        var late = Baseline.Start();
        late.Trip("10:30", ("oosterwijk", late.Due("oosterwijk")));
        PlayAll(late);

        // An accident on the way, and the next stop's slot missed after it.
        var accident = With(s => s with
        {
            Stores = ["noordijk", "oosterwijk"],
            Incidents = [Accident("noordweg-4", "08:07", "09:37")],
        }).Start();
        accident.Trip("08:00", ("noordijk", accident.Due("noordijk")), ("oosterwijk", accident.Due("oosterwijk")));
        PlayAll(accident);

        // A backroom too small, with unpaid stock thrown out to make room.
        var probe = Baseline.Start();
        var cola = probe.DueToday("megamall", "cola") + probe.DueTomorrow("megamall", "cola") + 20;
        var room = probe.Scenario.Lines.Sum(l => probe.StoreStock("megamall", l) + probe.DueToday("megamall", l)) + cola - probe.DueToday("megamall", "cola") - 5;
        var tight = Baseline.Store("megamall", s => s with { Room = s.Room with { Ambient = room } }).Start();
        tight.Trip("06:00", ("megamall", [("cola", cola)]), ("megamall", tight.Due("megamall").Where(d => d.Line != "cola").ToArray()));
        PlayAll(tight);

        // A backroom too small with nothing unpaid in it to throw out.
        var full = Baseline.Store("megamall", s => s with { Room = s.Room with { Ambient = probe.Scenario.Lines.Sum(l => probe.StoreStock("megamall", l) + probe.DueToday("megamall", l)) - 3 } }).Start();
        full.Trip("06:00", ("megamall", full.Due("megamall")));
        PlayAll(full);

        // Milk that keeps a day, delivered early and extra.
        var milk = With(s => s with
            {
                Lines = ["milk"],
                Stores = ["oosterwijk"],
                Fleet = [new FleetEntry { Id = "cool-1", Name = "Chilled van 1", Type = "chilled-van" }],
                DepotStock = [new LineCases { Line = "milk", Cases = 60 }],
            })
            .Line("milk", l => l with { ShelfLifeDays = 1 })
            .Store("oosterwijk", s => s with { Room = s.Room with { Chilled = 100 } })
            .Start();
        var due = milk.DueToday("oosterwijk", "milk") + milk.DueTomorrow("oosterwijk", "milk") + 5;
        milk.Trip("cool-1", "tom", "07:30", ("oosterwijk", [("milk", due)]));
        PlayAll(milk);

        // Too little at the depot.
        var empty = With(s => s with { DepotStock = [new LineCases { Line = "cola", Cases = 4 }] }).Start();
        PlayAll(empty);

        var sessions = new[] { late, accident, tight, full, milk, empty };
        foreach (var session in sessions)
        {
            AssertCovered(session);
        }

        var kinds = sessions.SelectMany(s => s.Causes).Select(c => c.Kind).ToHashSet();
        var missing = string.Join(", ", new[]
            {
                CauseKind.SlotMissed,
                CauseKind.Accident,
                CauseKind.BackroomFull,
                CauseKind.MadeRoom,
                CauseKind.OverDelivery,
                CauseKind.EarlyDelivery,
                CauseKind.ShelfLife,
                CauseKind.DepotStockout,
                CauseKind.NotPlanned,
                CauseKind.ShortDelivered,
            }.Where(k => !kinds.Contains(k)));
        Assert.True(missing.Length == 0, $"no {missing}");
    }

    private static void PlayAll(GameSession session)
    {
        while (session.Phase != DayPhase.Ended)
        {
            session.PlayDay();
            session.Ok(new NextDay());
        }
    }

    private static void AssertCovered(GameSession session)
    {
        foreach (var failure in session.Events.Where(e => NeedCauses.Contains(e.Kind)))
        {
            Assert.True(failure.Cause >= 0, $"no cause for: {failure.ToLogLine()}");
        }

        foreach (var cause in session.Causes)
        {
            Assert.NotEqual(CauseKind.None, cause.Kind);
            Assert.False(string.IsNullOrWhiteSpace(cause.Text), $"cause {cause.Id} has no text");
            Assert.DoesNotContain('{', cause.Text);

            // A cause's parents are roots: the review explains any failure in two clicks.
            Assert.All(cause.Parents, p => Assert.Empty(session.Causes[p].Parents));
        }

        foreach (var failure in session.Reviews.SelectMany(r => r.Failures))
        {
            Assert.NotEmpty(failure.Chain);
            Assert.DoesNotContain('{', failure.Text);
            Assert.All(failure.Chain, step => Assert.InRange(step.Depth, 1, 2));
        }
    }
}
