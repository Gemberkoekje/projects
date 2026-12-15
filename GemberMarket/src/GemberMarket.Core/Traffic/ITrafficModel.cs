using GemberMarket.Core.Map;

namespace GemberMarket.Core.Traffic;

/// <summary>
/// The traffic model (BUILD_BRIEF §6.3): how long a segment takes when entered at a time, why, and what a
/// driver expects it to take. The MVP's <see cref="CurveTrafficModel"/> sits behind it, so the GDD's flow
/// model can replace it later without the rest of the simulation noticing.
/// </summary>
public interface ITrafficModel
{
    /// <summary>The map it runs on.</summary>
    RoadMap Map { get; }

    /// <summary>Every incident in the world; indices into this list identify them to <see cref="TrafficKnowledge"/>.</summary>
    IReadOnlyList<Incident> Incidents { get; }

    /// <summary>The time a segment takes on an empty road.</summary>
    /// <param name="segment">The segment's index.</param>
    /// <returns>Seconds.</returns>
    double FreeFlowSeconds(int segment);

    /// <summary>The rush-hour factor on a segment at a time, 1 or more.</summary>
    /// <param name="segment">The segment's index.</param>
    /// <param name="time">Game seconds.</param>
    /// <returns>The factor.</returns>
    double RushHourFactor(int segment, int time);

    /// <summary>The rush-hour factor times the factors of incidents active there: what the map's colour shows.</summary>
    /// <param name="segment">The segment's index.</param>
    /// <param name="time">Game seconds.</param>
    /// <returns>The factor.</returns>
    double CongestionFactor(int segment, int time);

    /// <summary>The congestion level, 0 (free) to 3 (jam), from <see cref="CongestionFactor"/>.</summary>
    /// <param name="segment">The segment's index.</param>
    /// <param name="time">Game seconds.</param>
    /// <returns>The level.</returns>
    int CongestionLevel(int segment, int time);

    /// <summary>The time a van entering the segment at a time really takes.</summary>
    /// <param name="segment">The segment's index.</param>
    /// <param name="time">Game seconds when it enters.</param>
    /// <returns>Seconds.</returns>
    double TravelSeconds(int segment, int time);

    /// <summary>Why <see cref="TravelSeconds"/> is more than free flow, split by cause; the shares add up to the difference.</summary>
    /// <param name="segment">The segment's index.</param>
    /// <param name="time">Game seconds when it enters.</param>
    /// <returns>The split.</returns>
    DelaySplit SplitDelay(int segment, int time);

    /// <summary>The typical and worst-case time someone with this knowledge expects, planning now for a later entry.</summary>
    /// <param name="segment">The segment's index.</param>
    /// <param name="entryTime">Game seconds when they'd enter it.</param>
    /// <param name="now">Game seconds now, when they plan.</param>
    /// <param name="knowledge">What they know.</param>
    /// <returns>The estimate.</returns>
    TravelEstimate Estimate(int segment, int entryTime, int now, TrafficKnowledge knowledge);
}
