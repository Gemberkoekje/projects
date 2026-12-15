using GemberMarket.Core.Bots;
using GemberMarket.Core.Commands;
using GemberMarket.Core.Content;
using GemberMarket.Core.Game;
using GemberMarket.Core.Saves;
using static GemberMarket.Core.Tests.TestGame;

namespace GemberMarket.Core.Tests;

/// <summary>Saves, replay and determinism (BUILD_BRIEF §5.6, golden rule 4).</summary>
public sealed class ReplayTests
{
    private static GameContent Accident => With(s => s with
    {
        Stores = ["noordijk", "oosterwijk"],
        Incidents = [TestGame.Accident("noordweg-4", "08:07", "09:37")],
    });

    [Fact]
    public void AWholeScenarioLoadsFromItsSaveToTheSameDays()
    {
        var session = Baseline.Start(seed: 4);
        NaiveBot.Play(session);

        var loaded = GameSession.Load(Baseline, SaveJson.Read(SaveJson.Write(session.Save())));

        Assert.Equal(DayPhase.Ended, loaded.Phase);
        Assert.Equal(session.Balance, loaded.Balance);
        Assert.Equal(session.Events.Count, loaded.Events.Count);
        Assert.Equal(session.LogHash(), loaded.LogHash());
    }

    [Fact]
    public void ASaveMadeAtAPauseGoesOnAsTheOriginalDoes()
    {
        var session = Accident.Start();
        session.Trip("08:00", ("noordijk", session.Due("noordijk")), ("oosterwijk", session.Due("oosterwijk")));
        session.Ok(new StartDay());
        var result = session.Advance(At("12:00"));
        Assert.True(result.Paused);

        // A command at the pause falls between two happenings of the same second; the save must put it back there.
        session.Ok(new SetAutoPause { Kinds = [] });
        var loaded = GameSession.Load(Accident, SaveJson.Read(SaveJson.Write(session.Save())));
        Assert.Equal(session.Now, loaded.Now);
        Assert.Equal(session.LogHash(), loaded.LogHash());

        session.PlayDay();
        loaded.PlayDay();
        Assert.Equal(session.LogHash(), loaded.LogHash());
    }

    [Fact]
    public void ADayIsTheSameInOneStepOrInManySmallOnes()
    {
        static string Play(int step)
        {
            var session = Accident.Start(seed: 2);
            session.Trip("08:00", ("noordijk", session.Due("noordijk")), ("oosterwijk", session.Due("oosterwijk")));
            session.Ok(new StartDay());
            var end = At("22:00");
            while (session.Now < end)
            {
                session.Advance(Math.Min(end, session.Now + step));
            }

            session.Ok(new EndDay());
            session.Ok(new NextDay());
            return session.LogHash();
        }

        var once = Play(24 * 3600);
        Assert.Equal(once, Play(60));
        Assert.Equal(once, Play(7));
    }

    [Fact]
    public void TheSameSeedAndCommandsGiveTheSameDaysAndAnotherSeedOthers()
    {
        static string Play(ulong seed)
        {
            var session = Baseline.Start(seed);
            NaiveBot.Play(session);
            return session.LogHash();
        }

        Assert.Equal(Play(5), Play(5));
        Assert.NotEqual(Play(5), Play(6));
    }

    [Fact]
    public void ASaveOfAnotherFormatIsRefused()
    {
        var save = Baseline.Start().Save() with { FormatVersion = GameSession.SaveFormatVersion + 1 };

        Assert.Throws<InvalidDataException>(() => GameSession.Load(Baseline, save));
    }
}
