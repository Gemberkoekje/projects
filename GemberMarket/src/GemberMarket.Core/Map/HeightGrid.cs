namespace GemberMarket.Core.Map;

/// <summary>
/// The ground's height over a region, in metres above the sea, from a grid of samples: below zero in the sea and in a
/// polder. Between the samples the height runs smoothly (Catmull-Rom in both directions, so it passes through every
/// sample); outside the grid it keeps the height of the edge. Immutable, so safe to read from several threads.
/// </summary>
public sealed class HeightGrid
{
    private readonly double[] samples;

    /// <summary>A grid of heights.</summary>
    /// <param name="origin">Where the first sample of the first row lies.</param>
    /// <param name="step">Metres between samples, east and south.</param>
    /// <param name="rows">The rows from north to south, each from west to east and all as long.</param>
    public HeightGrid(MapPoint origin, double step, IReadOnlyList<IReadOnlyList<double>> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(step);
        if (rows.Count == 0 || rows[0].Count == 0 || rows.Any(r => r.Count != rows[0].Count))
        {
            throw new ArgumentException("The rows of a height grid are all as long, and not empty.", nameof(rows));
        }

        Origin = origin;
        Step = step;
        Rows = rows.Count;
        Columns = rows[0].Count;
        samples = rows.SelectMany(r => r).ToArray();
    }

    /// <summary>Where the first sample of the first row lies.</summary>
    public MapPoint Origin { get; }

    /// <summary>Metres between samples.</summary>
    public double Step { get; }

    /// <summary>Samples from west to east.</summary>
    public int Columns { get; }

    /// <summary>Samples from north to south.</summary>
    public int Rows { get; }

    /// <summary>The height of one sample; a column or row outside the grid gives the nearest one's.</summary>
    /// <param name="column">Its place from the west.</param>
    /// <param name="row">Its place from the north.</param>
    /// <returns>Metres above the sea.</returns>
    public double Sample(int column, int row) =>
        samples[(Math.Clamp(row, 0, Rows - 1) * Columns) + Math.Clamp(column, 0, Columns - 1)];

    /// <summary>The height at a point.</summary>
    /// <param name="point">The point, in metres.</param>
    /// <returns>Metres above the sea.</returns>
    public double HeightAt(MapPoint point)
    {
        var u = Math.Clamp((point.X - Origin.X) / Step, 0, Columns - 1);
        var v = Math.Clamp((point.Y - Origin.Y) / Step, 0, Rows - 1);
        var column = (int)u;
        var row = (int)v;
        var s = u - column;
        return Between(
            Along(column, row - 1, s),
            Along(column, row, s),
            Along(column, row + 1, s),
            Along(column, row + 2, s),
            v - row);
    }

    /// <summary>The height lines at one height, with the higher ground always on the same side.</summary>
    /// <param name="height">Metres above the sea.</param>
    /// <param name="spacing">How finely to follow them, in metres.</param>
    /// <returns>The lines; one that goes all the way round ends where it starts.</returns>
    public IReadOnlyList<IReadOnlyList<MapPoint>> HeightLines(double height, double spacing)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(spacing);
        var across = (int)((Columns - 1) * Step / spacing) + 1;
        var down = (int)((Rows - 1) * Step / spacing) + 1;
        var values = new double[across * down];
        for (var i = 0; i < values.Length; i++)
        {
            values[i] = HeightAt(At(i % across, i / across, spacing)) - height;
        }

        var crossings = new Dictionary<int, MapPoint>();
        var next = new SortedDictionary<int, int>();
        for (var corner = 0; corner < across * (down - 1); corner++)
        {
            if (corner % across < across - 1)
            {
                Cross(values, corner, across, spacing, crossings, next);
            }
        }

        // First the lines that run off the grid, each from its own start; what is left goes round.
        var entered = next.Values.ToHashSet();
        var starts = next.Keys.Where(k => !entered.Contains(k)).Concat(next.Keys).ToArray();
        var lines = new List<IReadOnlyList<MapPoint>>();
        foreach (var start in starts)
        {
            var line = new List<MapPoint>();
            for (var at = start; next.Remove(at, out var to); at = to)
            {
                if (line.Count == 0)
                {
                    line.Add(crossings[at]);
                }

                line.Add(crossings[to]);
            }

            if (line.Count > 0)
            {
                lines.Add(line);
            }
        }

        return lines;
    }

    // One cell (marching squares): where the height line crosses its sides, and from which crossing it goes to which. A
    // side is known by its first corner, times two, plus one when it runs south.
    private void Cross(double[] values, int corner, int across, double spacing, Dictionary<int, MapPoint> crossings, SortedDictionary<int, int> next)
    {
        ReadOnlySpan<int> corners = [corner, corner + 1, corner + across + 1, corner + across];
        ReadOnlySpan<int> sides = [corner * 2, ((corner + 1) * 2) + 1, (corner + across) * 2, (corner * 2) + 1];
        Span<int> leaving = stackalloc int[2];
        Span<int> entering = stackalloc int[2];
        var left = 0;
        var entered = 0;
        for (var k = 0; k < 4; k++)
        {
            var a = corners[k];
            var b = corners[(k + 1) % 4];
            if (values[a] >= 0 == values[b] >= 0)
            {
                continue;
            }

            var t = values[a] / (values[a] - values[b]);
            var from = At(a % across, a / across, spacing);
            var to = At(b % across, b / across, spacing);
            crossings[sides[k]] = new MapPoint(from.X + ((to.X - from.X) * t), from.Y + ((to.Y - from.Y) * t));
            if (values[a] >= 0)
            {
                leaving[left++] = sides[k];
            }
            else
            {
                entering[entered++] = sides[k];
            }
        }

        for (var k = 0; k < left; k++)
        {
            next[leaving[k]] = entering[k];
        }
    }

    private MapPoint At(int i, int j, double spacing) => new(Origin.X + (i * spacing), Origin.Y + (j * spacing));

    private double Along(int column, int row, double t) =>
        Between(Sample(column - 1, row), Sample(column, row), Sample(column + 1, row), Sample(column + 2, row), t);

    private static double Between(double before, double from, double to, double after, double t) =>
        from + (0.5 * t * (to - before + (t * ((2 * before) - (5 * from) + (4 * to) - after + (t * ((3 * (from - to)) + after - before))))));
}
