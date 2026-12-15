using GemberMarket.Core.Causes;
using GemberMarket.Core.Content;
using GemberMarket.Core.Game;
using GemberMarket.Core.Map;

namespace GemberMarket.Core.Traffic;

/// <summary>
/// The MVP's traffic model (BUILD_BRIEF §6.3). A van entering segment s at time t takes its free-flow time
/// × the rush-hour factor m(t) × the factors of incidents active there × a trip variation v. The variation
/// is a counter-based draw per (segment, time block) put through a right-skewed quantile shape:
/// v = 1 + spread × shape(u), so the same segment in the same block is equally slow for everyone.
/// </summary>
public sealed class CurveTrafficModel : ITrafficModel
{
    private const double MetresPerSecondPerKmh = 1 / 3.6;
    private const int MaximumFactors = 8;
    private static readonly double[] Factorials = [1, 1, 2, 6, 24, 120, 720, 5040, 40320];
    private readonly ulong worldSeed;
    private readonly int blockSeconds;
    private readonly double[] freeFlow;
    private readonly double[] spread;
    private readonly PiecewiseLinear[] curveOf;
    private readonly PiecewiseLinear shape;
    private readonly double[] levels;
    private readonly double typicalShape;
    private readonly double worstShape;
    private readonly Incident[] incidents;

    /// <summary>A model for a map, with the incidents of the day.</summary>
    /// <param name="map">The map.</param>
    /// <param name="content">Road types, curves and balance numbers.</param>
    /// <param name="worldSeed">The scenario's seed, for the trip variation.</param>
    /// <param name="incidents">Every incident, foreseeable or not; the order identifies them.</param>
    public CurveTrafficModel(RoadMap map, TrafficContent content, ulong worldSeed, IReadOnlyList<Incident> incidents)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(incidents);
        Map = map;
        this.worldSeed = worldSeed;
        this.incidents = [.. incidents];
        blockSeconds = content.Balance.Clock.BlockMinutes * 60;
        var curves = content.RoadTypes.Curves.ToDictionary(
            c => c.Id,
            c => new PiecewiseLinear(c.Points.Select(p => ((double)p.At.Seconds, p.Factor)).ToList()),
            StringComparer.Ordinal);
        shape = new PiecewiseLinear(content.RoadTypes.Variation.Quantiles.Select(q => (q.P, q.Value)).ToList());
        var traffic = content.Balance.Traffic;
        levels = [.. traffic.CongestionLevels];
        typicalShape = shape.At(traffic.TypicalPercentile);
        worstShape = shape.At(traffic.WorstPercentile);

        freeFlow = new double[map.SegmentCount];
        spread = new double[map.SegmentCount];
        curveOf = new PiecewiseLinear[map.SegmentCount];
        for (var s = 0; s < map.SegmentCount; s++)
        {
            var segment = map.Segment(s);
            var type = content.RoadType(segment.RoadType);
            var speed = segment.SpeedLimit > 0 ? segment.SpeedLimit : type.Speed;
            freeFlow[s] = map.SegmentLength(s) / (speed * MetresPerSecondPerKmh);
            spread[s] = type.Spread;
            curveOf[s] = curves[segment.Curve.Length > 0 ? segment.Curve : type.Curve];
        }
    }

    /// <inheritdoc/>
    public RoadMap Map { get; }

    /// <inheritdoc/>
    public IReadOnlyList<Incident> Incidents => incidents;

    /// <inheritdoc/>
    public double FreeFlowSeconds(int segment) => freeFlow[segment];

    /// <inheritdoc/>
    public double RushHourFactor(int segment, int time) => curveOf[segment].At(GameTime.TimeOfDay(time));

    /// <summary>The trip variation v for a segment entered at a time: the same for everyone in the same block.</summary>
    /// <param name="segment">The segment's index.</param>
    /// <param name="time">Game seconds when it is entered.</param>
    /// <returns>v, around 1.</returns>
    public double Variation(int segment, int time)
    {
        var draw = CounterRandom.Unit(worldSeed, RandomStream.TrafficVariation, segment, time / blockSeconds);
        return 1 + (spread[segment] * shape.At(draw));
    }

    /// <inheritdoc/>
    public double CongestionFactor(int segment, int time) => RushHourFactor(segment, time) * IncidentFactor(segment, time);

    /// <inheritdoc/>
    public int CongestionLevel(int segment, int time)
    {
        var factor = CongestionFactor(segment, time);
        var level = 0;
        while (level < levels.Length && factor >= levels[level])
        {
            level++;
        }

        return level;
    }

    /// <inheritdoc/>
    public double TravelSeconds(int segment, int time) =>
        freeFlow[segment] * CongestionFactor(segment, time) * Variation(segment, time);

    /// <inheritdoc/>
    public DelaySplit SplitDelay(int segment, int time)
    {
        // The delay F × (x1 × x2 × … − 1) is split over its factors by their Shapley values: each factor gets
        // its marginal effect averaged over every order of applying them, so the shares add up to the delay
        // and don't depend on the order the factors are listed in.
        Span<double> factors = stackalloc double[MaximumFactors];
        Span<int> owners = stackalloc int[MaximumFactors];
        var n = 0;
        factors[n] = RushHourFactor(segment, time);
        owners[n++] = -1;
        for (var i = 0; i < incidents.Length; i++)
        {
            if (incidents[i].IsActive(time) && incidents[i].Affects(segment))
            {
                if (n == MaximumFactors - 1)
                {
                    throw new InvalidOperationException($"More than {MaximumFactors - 2} incidents on one segment.");
                }

                factors[n] = incidents[i].FactorOn(segment);
                owners[n++] = i;
            }
        }

        factors[n] = Variation(segment, time);
        owners[n++] = -2;

        Span<double> products = stackalloc double[1 << n];
        for (var mask = 0; mask < products.Length; mask++)
        {
            var product = 1.0;
            for (var k = 0; k < n; k++)
            {
                if ((mask & (1 << k)) != 0)
                {
                    product *= factors[k];
                }
            }

            products[mask] = product;
        }

        var split = default(DelaySplit);
        for (var k = 0; k < n; k++)
        {
            var weighted = 0.0;
            for (var mask = 0; mask < products.Length; mask++)
            {
                if ((mask & (1 << k)) == 0)
                {
                    var size = System.Numerics.BitOperations.PopCount((uint)mask);
                    weighted += Factorials[size] * Factorials[n - size - 1] / Factorials[n] * products[mask];
                }
            }

            var seconds = freeFlow[segment] * (factors[k] - 1) * weighted;
            switch (owners[k])
            {
                case -1:
                    split.Add(CauseKind.RushHour, "", seconds);
                    break;
                case -2:
                    split.Add(CauseKind.TripVariation, "", seconds);
                    break;
                default:
                    split.Add(incidents[owners[k]].Cause, incidents[owners[k]].Id, seconds);
                    break;
            }
        }

        return split;
    }

    /// <inheritdoc/>
    public TravelEstimate Estimate(int segment, int entryTime, int now, TrafficKnowledge knowledge)
    {
        ArgumentNullException.ThrowIfNull(knowledge);
        var rush = knowledge.KnowsRushHour ? RushHourFactor(segment, entryTime) : 1;
        rush = Math.Max(rush, knowledge.JamFactor(segment, entryTime));
        var known = 1.0;
        for (var i = 0; i < incidents.Length; i++)
        {
            if (incidents[i].Affects(segment) && knowledge.Expects(incidents[i], i, entryTime, now))
            {
                known *= incidents[i].FactorOn(segment);
            }
        }

        var expected = freeFlow[segment] * rush * known;
        return new TravelEstimate(
            expected * (1 + (spread[segment] * typicalShape)),
            expected * (1 + (spread[segment] * worstShape)));
    }

    private double IncidentFactor(int segment, int time)
    {
        var factor = 1.0;
        for (var i = 0; i < incidents.Length; i++)
        {
            if (incidents[i].IsActive(time))
            {
                factor *= incidents[i].FactorOn(segment);
            }
        }

        return factor;
    }
}
