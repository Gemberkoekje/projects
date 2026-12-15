using GemberMarket.Core.Visual;

namespace GemberMarket.Core.Game;

/// <summary>The frame buffer (BUILD_BRIEF §5.7): where each van is and how busy each road is, as projections of the simulation.</summary>
public sealed partial class GameSession
{
    /// <summary>A buffer with a slot per fleet vehicle, livery by vehicle type, and one per segment.</summary>
    /// <returns>The buffer.</returns>
    public FrameBuffer CreateBuffer() =>
        new(vehicles.Select(v => new VehicleInfo(v.Entry.Id, v.Entry.Name, v.Type.Id)).ToArray(), Content.Map.SegmentCount);

    /// <summary>
    /// Fills the buffer for a moment between <see cref="Now"/> and the next happening: a van between the entry and exit
    /// times fixed for its segment is drawn that far along it. Allocates nothing.
    /// </summary>
    /// <param name="buffer">A buffer from <see cref="CreateBuffer"/>.</param>
    /// <param name="time">Game seconds, fractional.</param>
    public void Fill(FrameBuffer buffer, double time)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        buffer.Time = time;
        var at = (int)Math.Floor(time);
        var frames = buffer.Vehicles;
        for (var v = 0; v < vehicles.Length && v < frames.Length; v++)
        {
            frames[v] = VehicleFrameAt(vehicles[v], time, at);
        }

        var segments = buffer.Segments;
        for (var s = 0; s < segments.Length; s++)
        {
            var factor = model.CongestionFactor(s, at);
            segments[s] = new SegmentFrame(Math.Clamp((factor - 1) / 2, 0, 1), 1 / factor, model.CongestionLevel(s, at));
        }
    }

    private VehicleFrame VehicleFrameAt(Fleet.VehicleState vehicle, double time, int at)
    {
        if (vehicle.BusyTrip < 0)
        {
            return default;
        }

        var trip = trips[vehicle.BusyTrip];
        if (trip.Drives.Count == 0 || trip.Status == TripStatus.Loading)
        {
            return default;
        }

        var drive = trip.Drives[^1];
        var legs = drive.Legs;
        if (legs.Count == 0)
        {
            return default;
        }

        var leg = legs[^1];
        for (var i = legs.Count - 1; i >= 0 && legs[i].Enter > at; i--)
        {
            leg = legs[i];
        }

        var reverse = !graph.Forward(leg.Arc);
        if (trip.Status is TripStatus.Driving or TripStatus.Break && time < leg.Exit)
        {
            var fraction = Math.Clamp((time - leg.Enter) / Math.Max(1, leg.Exit - leg.Enter), 0, 1);
            var level = model.CongestionLevel(leg.Segment, leg.Enter);
            var motion = trip.Status == TripStatus.Break ? VehicleMotion.Stopped
                : level >= 3 ? VehicleMotion.Queuing
                : level >= 2 ? VehicleMotion.Slowing
                : VehicleMotion.Driving;
            return new VehicleFrame(true, leg.Segment, reverse ? 1 - fraction : fraction, reverse, 0, motion, false);
        }

        var end = reverse ? 0 : 1;
        var unloading = trip.Status == TripStatus.Unloading;
        return new VehicleFrame(true, leg.Segment, end, reverse, 0, unloading ? VehicleMotion.Unloading : VehicleMotion.Stopped, unloading);
    }
}
