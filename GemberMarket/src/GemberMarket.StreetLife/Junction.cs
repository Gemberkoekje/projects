namespace GemberMarket.StreetLife;

/// <summary>Where roads meet: one node of the map, or several that lie so close together that they are one place.</summary>
public sealed class Junction
{
    internal Junction(int index, IReadOnlyList<int> nodes, Vector2 at)
    {
        Index = index;
        Nodes = nodes;
        At = at;
    }

    /// <summary>Its place in the network's list.</summary>
    public int Index { get; }

    /// <summary>The map's nodes in it.</summary>
    public IReadOnlyList<int> Nodes { get; }

    /// <summary>Its middle.</summary>
    public Vector2 At { get; }

    /// <summary>The roads that leave it, clockwise.</summary>
    public IReadOnlyList<Arm> Arms => arms;

    /// <summary>The lanes and bike lanes that lead to it.</summary>
    public IReadOnlyList<Way> Arriving => arriving;

    internal List<Arm> arms = [];
    internal List<Way> arriving = [];
}
