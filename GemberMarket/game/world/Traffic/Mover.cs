namespace GemberMarket.Presentation.World.Traffic;

/// <summary>One decorative car or cyclist in the living street (<see cref="TrafficSim"/>).</summary>
internal sealed class Mover
{
    /// <summary>A new mover; <paramref name="id"/> counts the movers made since the street was reset.</summary>
    public Mover(int id, DecorKind kind)
    {
        Id = id;
        Kind = kind;
    }

    /// <summary>Counts the movers made since the street was reset.</summary>
    public int Id { get; }

    /// <summary>Car or bike.</summary>
    public DecorKind Kind { get; }

    /// <summary>Cars: the index of its model in kit/traffic.json.</summary>
    public int Model { get; init; }

    /// <summary>Its length in metres, front to back.</summary>
    public float Length { get; init; }

    /// <summary>Its width in metres.</summary>
    public float Width { get; init; }

    /// <summary>Its paint (cars) or frame (bikes) colour index.</summary>
    public int Paint { get; init; }

    /// <summary>Cyclists: shirt, trousers, skin and hair colour indices, packed as the shader takes them.</summary>
    public (int Shirt, int Trousers, int Skin, int Hair) Clothes { get; init; }

    /// <summary>Its own share of the road's speed, around 1.</summary>
    public float Keen { get; init; } = 1;

    /// <summary>How far it drives before it heads for the nearest way out, in metres.</summary>
    public float Trip { get; init; }

    /// <summary>The edge its front is on.</summary>
    public int Edge { get; set; }

    /// <summary>The edge it came from, where its back may still be (−1: none).</summary>
    public int PreviousEdge { get; set; } = -1;

    /// <summary>How far its front is along its edge, in metres.</summary>
    public float Position { get; set; }

    /// <summary>Its speed in m/s.</summary>
    public float Speed { get; set; }

    /// <summary>Its acceleration in the last step, in m/s².</summary>
    public float Acceleration { get; set; }

    /// <summary>How far it has driven, in metres.</summary>
    public float Driven { get; set; }

    /// <summary>The connector it means to take at the end of its lane (−1: not chosen yet, or none).</summary>
    public int Next { get; set; } = -1;

    /// <summary>Whether it chose to leave the network at the end of its lane.</summary>
    public bool Leaving { get; set; }

    /// <summary>Whether it may cross the junction ahead on <see cref="Next"/>.</summary>
    public bool Granted { get; set; }

    /// <summary>When it first asked to cross the junction ahead (−1: hasn't).</summary>
    public double AskedAt { get; set; } = -1;

    /// <summary>The connector it holds until its back is clear of it (−1: none).</summary>
    public int Held { get; set; } = -1;

    /// <summary>How long it has stood still, in seconds.</summary>
    public float Still { get; set; }

    /// <summary>Its offset to the right of its lane's middle, in metres.</summary>
    public float Lateral { get; set; }

    /// <summary>Cyclists: the pedals' phase in radians.</summary>
    public float Phase { get; set; }

    /// <summary>Whether its brake lights are on.</summary>
    public bool Braking { get; set; }
}
