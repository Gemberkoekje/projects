using Godot;

namespace GemberMarket.Presentation.World.Geometry;

/// <summary>
/// Things sorted into square cells by where they are, so that asking what is near a point doesn't go past everything
/// in the city. It only narrows the question down: the caller still tests each thing it gets. Not for use from more
/// than one thread while things are being added.
/// </summary>
/// <typeparam name="T">What is kept.</typeparam>
internal sealed class SpatialGrid<T>
{
    private readonly Dictionary<(int, int), List<T>> cells = [];
    private readonly float cell;

    /// <summary>A grid for questions that reach no further than <paramref name="reach"/> metres.</summary>
    /// <param name="reach">The farthest that anything is asked after.</param>
    /// <param name="cell">The size of a cell in metres.</param>
    public SpatialGrid(float reach, float cell = 16)
    {
        Reach = reach;
        this.cell = cell;
    }

    /// <summary>The farthest from a point that <see cref="Near"/> still finds everything.</summary>
    public float Reach { get; }

    /// <summary>Adds a thing that lies within <paramref name="bounds"/>.</summary>
    public void Add(Rect2 bounds, T thing)
    {
        var reached = bounds.Grow(Reach);
        var (x0, y0) = CellOf(reached.Position);
        var (x1, y1) = CellOf(reached.End);
        for (var y = y0; y <= y1; y++)
        {
            for (var x = x0; x <= x1; x++)
            {
                if (!cells.TryGetValue((x, y), out var list))
                {
                    cells[(x, y)] = list = [];
                }

                list.Add(thing);
            }
        }
    }

    /// <summary>Adds a thing that stands at a point.</summary>
    public void Add(Vector2 at, T thing) => Add(new Rect2(at, Vector2.Zero), thing);

    /// <summary>Everything within <see cref="Reach"/> of a point, and some things a little further off.</summary>
    /// <param name="at">The point.</param>
    /// <param name="within">How far the caller looks, at most <see cref="Reach"/>.</param>
    /// <returns>The things, in the order they were added.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The caller looks further than the grid was made for.</exception>
    public IReadOnlyList<T> Near(Vector2 at, float within)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(within, Reach);
        return cells.TryGetValue(CellOf(at), out var list) ? list : [];
    }

    private (int X, int Y) CellOf(Vector2 at) => ((int)MathF.Floor(at.X / cell), (int)MathF.Floor(at.Y / cell));
}
