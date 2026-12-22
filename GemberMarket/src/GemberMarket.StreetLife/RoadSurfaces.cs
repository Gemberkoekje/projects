namespace GemberMarket.StreetLife;

/// <summary>Where the roads lie, to keep people on foot off them.</summary>
internal sealed class RoadSurfaces
{
    private const float Square = 24;

    private readonly Dictionary<(int X, int Y), List<(Vector2 From, Vector2 To, float Half)>> pieces = [];

    /// <summary>Adds a road, up to its kerbs.</summary>
    public void Add(WayLine line, float half)
    {
        for (var i = 0; i + 1 < line.Points.Count; i++)
        {
            var (a, b) = (line.Points[i], line.Points[i + 1]);
            var low = Vector2.Min(a, b) - new Vector2(half);
            var high = Vector2.Max(a, b) + new Vector2(half);
            for (var x = Cell(low.X); x <= Cell(high.X); x++)
            {
                for (var y = Cell(low.Y); y <= Cell(high.Y); y++)
                {
                    if (!pieces.TryGetValue((x, y), out var here))
                    {
                        pieces[(x, y)] = here = [];
                    }

                    here.Add((a, b, half));
                }
            }
        }
    }

    /// <summary>How far a point is inside the kerb of a road, in metres; 0 beside the roads.</summary>
    public float Depth(Vector2 at)
    {
        var most = 0f;
        foreach (var (from, to, half) in pieces.GetValueOrDefault((Cell(at.X), Cell(at.Y)), []))
        {
            var piece = to - from;
            var t = Math.Clamp(Vector2.Dot(at - from, piece) / Math.Max(piece.LengthSquared(), 1e-6f), 0, 1);
            most = Math.Max(most, half - Vector2.Distance(at, from + (piece * t)));
        }

        return most;
    }

    private static int Cell(float at) => (int)MathF.Floor(at / Square);
}
