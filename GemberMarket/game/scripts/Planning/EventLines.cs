using GemberMarket.Core.Events;
using GemberMarket.Core.Game;
using GemberMarket.Core.Projections;
using GemberMarket.Core.Text;

namespace GemberMarket.Presentation.Planning;

/// <summary>Turns the day's events into the log's lines, with names in place of ids.</summary>
public sealed class EventLines
{
    private readonly UiText text;
    private readonly Dictionary<string, string> names = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (string Vehicle, string Driver)> trips = new(StringComparer.Ordinal);
    private readonly HashSet<EventKind> logged = [.. UiTextKeys.LoggedKinds];

    /// <summary>Learns the scenario's names from a view.</summary>
    /// <param name="texts">The view's texts.</param>
    /// <param name="view">Any view of the session.</param>
    public EventLines(UiText texts, PlanView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        text = texts;
        foreach (var store in view.Stores)
        {
            names[store.Id] = store.Name;
        }

        foreach (var vehicle in view.Vehicles)
        {
            names[vehicle.Id] = vehicle.Name;
        }

        foreach (var driver in view.Drivers)
        {
            names[driver.Id] = driver.Name;
        }

        foreach (var line in view.Depot)
        {
            names[line.Line] = line.Name;
        }
    }

    /// <summary>Learns the vehicle and driver of today's trips, for events that only name the trip.</summary>
    /// <param name="view">A view of the day.</param>
    public void Remember(PlanView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        foreach (var trip in view.Trips)
        {
            trips[trip.Id] = (trip.VehicleName, trip.DriverName);
        }
    }

    /// <summary>Whether the log shows an event.</summary>
    /// <param name="e">The event.</param>
    /// <returns>True for the kinds in <see cref="UiTextKeys.LoggedKinds"/>.</returns>
    public bool Shows(GameEvent e) => logged.Contains(e.Kind);

    /// <summary>The event as a line of the log, with its time in front.</summary>
    /// <param name="e">The event.</param>
    /// <returns>Such as "07:30 Van 1 left the depot with Tom de Vries".</returns>
    public string Line(GameEvent e)
    {
        ArgumentNullException.ThrowIfNull(e);
        return $"{GameTime.Clock(e.Time)}  {Describe(e)}";
    }

    /// <summary>The event in words, without its time.</summary>
    /// <param name="e">The event.</param>
    /// <returns>The text; the kind's name for kinds the log doesn't show.</returns>
    public string Describe(GameEvent e)
    {
        ArgumentNullException.ThrowIfNull(e);
        if (!Shows(e))
        {
            return e.Kind.ToString();
        }

        var minutes = UiText.Number((int)Math.Ceiling(e.Seconds / 60.0));
        var trip = trips.TryGetValue(e.Trip, out var known) ? known : ("", "");
        return text.T(
            UiTextKeys.LogKey(e.Kind),
            ("vehicle", e.Vehicle.Length > 0 ? Name(e.Vehicle) : trip.Item1),
            ("driver", e.Driver.Length > 0 ? Name(e.Driver) : trip.Item2),
            ("store", Name(e.Store)),
            ("line", Name(e.Line)),
            ("cases", UiText.Number(e.Cases)),
            ("minutes", minutes),
            ("text", e.Text));
    }

    private string Name(string id) => names.TryGetValue(id, out var name) ? name : id;
}
