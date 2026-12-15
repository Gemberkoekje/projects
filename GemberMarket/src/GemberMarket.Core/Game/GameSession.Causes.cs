using System.Globalization;
using GemberMarket.Core.Causes;
using GemberMarket.Core.Events;
using GemberMarket.Core.Staff;
using GemberMarket.Core.Stores;
using GemberMarket.Core.Text;

namespace GemberMarket.Core.Game;

/// <summary>Causes, money and goodwill: the bookkeeping every rule goes through (BUILD_BRIEF §5.4, §6.9, §6.12).</summary>
public sealed partial class GameSession
{
    /// <summary>The demand events, such as a heatwave, by id: for cause texts.</summary>
    private string EventName(string id) => Scenario.DemandEvents.FirstOrDefault(e => e.Id == id)?.Name ?? id;

    // Records a cause with its text and returns its id.
    private int AddCause(CauseKind kind, string variant, bool foreseeable, Func<Cause, Cause> fill)
    {
        var cause = fill(new Cause { Id = causes.Count, Kind = kind, Variant = variant, Foreseeable = foreseeable, Time = Now, Text = "" });
        causes.Add(cause with { Text = CauseText(cause) });
        return cause.Id;
    }

    private string CauseText(Cause cause)
    {
        var vehicle = vehicles.FirstOrDefault(v => v.Entry.Id == cause.Vehicle);
        var driver = drivers.FirstOrDefault(d => d.Entry.Id == cause.Driver);
        var store = stores.FirstOrDefault(s => s.Entry.Id == cause.Store);
        var line = lines.FirstOrDefault(l => l.Id == cause.Line);
        var incident = incidents.FirstOrDefault(i => i.Id == cause.Incident);
        var road = incident?.Road ?? (cause.Segment >= 0 ? Content.Map.Segment(cause.Segment).Name : "");
        var station = driver is null
            ? ""
            : Content.CauseTexts.Templates[driver.Entry.Radio == RadioStation.News ? GameTextKeys.StationNews : GameTextKeys.StationMusic];
        var minutes = Math.Max(1, (int)Math.Round(cause.Seconds / 60)).ToString(CultureInfo.InvariantCulture);
        var time = cause.Kind == CauseKind.NotPlanned && cause.Seconds > 0 ? GameTime.Clock((int)cause.Seconds) : GameTime.Clock(cause.Time);
        return GameTextKeys.Fill(
            Content.CauseTexts,
            GameTextKeys.CauseKey(cause.Kind, cause.Variant),
            ("road", road),
            ("minutes", minutes),
            ("vehicle", vehicle?.Entry.Name ?? cause.Vehicle),
            ("driver", driver?.Entry.Name ?? cause.Driver),
            ("station", station),
            ("line", line?.Name ?? cause.Line),
            ("store", store?.Name ?? cause.Store),
            ("cases", cause.Cases.ToString(CultureInfo.InvariantCulture)),
            ("time", time),
            ("owner", store?.Owner.Entry.Name ?? ""),
            ("event", EventName(cause.Incident)));
    }

    // A chain's roots: an intermediate cause stands for its parents, a root for itself.
    private List<int> Roots(int cause) =>
        causes[cause].Parents.Count > 0 ? [.. causes[cause].Parents] : [cause];

    private void ChangeGoodwill(StoreState store, double change, int cause)
    {
        var owner = store.Owner;
        var before = owner.Goodwill;
        owner.Goodwill = Math.Clamp(before + change, 0, 100);
        if (owner.Goodwill == before)
        {
            return;
        }

        Log(EventKind.GoodwillChanged, e => e with
        {
            Store = store.Entry.Id,
            Text = owner.Entry.Id,
            Change = owner.Goodwill - before,
            Level = owner.Goodwill,
            Cause = cause,
        });
    }

    private void Income(MoneyKind kind, decimal amount, Func<GameEvent, GameEvent> fill)
    {
        if (amount == 0)
        {
            return;
        }

        Balance += amount;
        Log(EventKind.PaymentReceived, e => fill(e with { Money = kind, Amount = amount }));
    }

    private void Cost(MoneyKind kind, decimal amount, Func<GameEvent, GameEvent> fill)
    {
        if (amount == 0)
        {
            return;
        }

        Balance -= amount;
        Log(EventKind.CostIncurred, e => fill(e with { Money = kind, Amount = amount }));
    }
}
