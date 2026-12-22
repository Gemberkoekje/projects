namespace GemberMarket.StreetLife;

/// <summary>
/// A stretch of the street network that is travelled one way, from its start to its end: a lane, the curve of a turn,
/// a pavement. Ways are joined end to start by <see cref="Next"/>.
/// </summary>
public sealed class Way
{
    // How hard vehicles brake for a bend, and how fast they take one, in m/s².
    private const float BrakeForBend = 1.5f;
    private const float SidewaysInBend = 1.9f;
    private readonly float[] bendSpeed;

    internal Way(int index, WayKind kind, WayLine line, float maximumSpeed)
    {
        Index = index;
        Kind = kind;
        Line = line;
        MaximumSpeed = maximumSpeed;
        bendSpeed = kind is WayKind.Pavement or WayKind.Corner or WayKind.Crossing ? [maximumSpeed] : BendSpeeds(line, maximumSpeed);
    }

    /// <summary>Its place in the network's list.</summary>
    public int Index { get; }

    /// <summary>What it is for.</summary>
    public WayKind Kind { get; }

    /// <summary>Its line on the map.</summary>
    public WayLine Line { get; }

    /// <summary>Its length in metres.</summary>
    public float Length => Line.Length;

    /// <summary>The road's maximum speed, in m/s.</summary>
    public float MaximumSpeed { get; }

    /// <summary>The map segment a lane or a pavement belongs to; -1 for the ways across a junction.</summary>
    public int Segment { get; internal init; } = -1;

    /// <summary>Whether a lane or a pavement is travelled from the segment's end to its start.</summary>
    public bool Reverse { get; internal init; }

    /// <summary>A lane's number: 0 is beside the kerb.</summary>
    public int Lane { get; internal init; }

    /// <summary>The junction a lane or a pavement leads to, or that the way crosses; its index in the network.</summary>
    public int Junction { get; internal init; } = -1;

    /// <summary>The arm of the junction it comes in by, and the one it goes out by, for ways across a junction.</summary>
    public (int In, int Out) Arms { get; internal init; } = (-1, -1);

    /// <summary>The ways that continue from its end.</summary>
    public IReadOnlyList<Way> Next => next;

    /// <summary>The ways that lead to its start.</summary>
    public IReadOnlyList<Way> Previous => previous;

    /// <summary>For a turn, the other turns of the junction that can't be driven at the same time.</summary>
    public IReadOnlyList<Conflict> Conflicts => conflicts;

    /// <summary>For a turn, the other turns from the same lane, and how far along them somebody is still in the way.</summary>
    public IReadOnlyList<(Way Other, float Until)> Siblings => siblings;

    /// <summary>For a turn, how far along it, or past its end, a vehicle's tail has to be before it is clear of the junction.</summary>
    public float ClearFrom { get; internal set; }

    /// <summary>For a turn, how far along it crosses the places where people walk over the road, by arm.</summary>
    public IReadOnlyList<(int Arm, float At)> CrossedAt => crossedAt;

    /// <summary>For a crossing, where on it the road begins and ends.</summary>
    public (float From, float To) Road { get; internal init; }

    /// <summary>For a lane of a two-way road with one lane each way, the lane beside it the other way; else -1.</summary>
    public int Opposite { get; internal set; } = -1;

    /// <summary>How far right of its line cyclists ride: they share a lane where there is no bike lane.</summary>
    public float BikeSide { get; internal init; }

    /// <summary>For a turn, how far beside its line cars drive, negative to the left: they swing out for a sharp corner.</summary>
    public float Swing { get; internal init; }

    /// <summary>The road's rank where roads meet: traffic on a busier type of road goes first.</summary>
    public int Rank { get; internal init; }

    /// <summary>For a turn, its bend in radians, positive to the right.</summary>
    public float Bend { get; internal init; }

    /// <summary>For a turn, whether there was another way to go: only then is it signalled.</summary>
    public bool IsChoice { get; internal set; }

    internal List<Way> next = [];
    internal List<Way> previous = [];
    internal List<Conflict> conflicts = [];
    internal List<(int Arm, float At)> crossedAt = [];
    internal List<(Way Other, float Until)> siblings = [];

    /// <summary>The fastest a vehicle can go at a distance along it with the bends ahead in it, in m/s.</summary>
    public float SpeedAt(float along) => bendSpeed[Math.Clamp((int)along, 0, bendSpeed.Length - 1)];

    private static float[] BendSpeeds(WayLine line, float maximum)
    {
        // By metre: the speed the curve there allows, then from the end backwards what braking for it allows.
        var speeds = new float[(int)line.Length + 2];
        for (var i = 0; i < speeds.Length; i++)
        {
            const float reach = 1.5f;
            var a = line.DirectionAt(Math.Max(0, i - reach));
            var b = line.DirectionAt(Math.Min(line.Length, i + reach));
            var bend = Math.Abs(MathF.Atan2((a.X * b.Y) - (a.Y * b.X), Vector2.Dot(a, b))) / (2 * reach);
            speeds[i] = Math.Min(maximum, MathF.Sqrt(SidewaysInBend / Math.Max(bend, 1e-4f)));
        }

        for (var i = speeds.Length - 2; i >= 0; i--)
        {
            speeds[i] = Math.Min(speeds[i], MathF.Sqrt((speeds[i + 1] * speeds[i + 1]) + (2 * BrakeForBend)));
        }

        return speeds;
    }
}
