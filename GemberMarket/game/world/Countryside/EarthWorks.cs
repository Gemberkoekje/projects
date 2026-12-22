using GemberMarket.Presentation.World.Geometry;
using Godot;

namespace GemberMarket.Presentation.World.Countryside;

/// <summary>
/// The long shapes that a country is made of: banks with a flat top and sloping sides, strips along a line, and solids
/// that keep one outline all the way. Banks go down through the ground, so nothing has to be cut to fit them.
/// </summary>
internal static class EarthWorks
{
    /// <summary>A bank along a part of a line, its top at the line's height.</summary>
    /// <param name="mesh">Where it is added.</param>
    /// <param name="line">The line.</param>
    /// <param name="from">Where along the line it starts.</param>
    /// <param name="to">Where it ends.</param>
    /// <param name="left">How far its top reaches to the left of the line.</param>
    /// <param name="right">How far it reaches to the right.</param>
    /// <param name="slope">How many metres its sides go out for every metre down.</param>
    /// <param name="bottom">The height at which its sides end, under the ground.</param>
    /// <param name="colour">Its colour.</param>
    public static void Bank(MeshBuilder mesh, HeightLine line, float from, float to, float left, float right, float slope, float bottom, Color colour)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        ArgumentNullException.ThrowIfNull(line);
        var rows = HeightLine.Stations(from, to, 9).Select(s =>
        {
            var out2 = Math.Max(0, line.HeightAt(s) - bottom) * slope;
            var foot = Math.Min(0, bottom - line.HeightAt(s));
            return new[] { line.At(s, -left - out2, foot), line.At(s, -left), line.At(s, right), line.At(s, right + out2, foot) };
        }).ToList();
        for (var i = 0; i + 1 < rows.Count; i++)
        {
            for (var k = 0; k < 3; k++)
            {
                mesh.Quad(rows[i][k], rows[i + 1][k], rows[i + 1][k + 1], rows[i][k + 1], colour, Vector3.Up);
            }
        }
    }

    /// <summary>The end of a bank that slopes down ahead, under the start of a bridge.</summary>
    /// <param name="mesh">Where it is added.</param>
    /// <param name="line">The line.</param>
    /// <param name="at">Where along the line the bank's top ends.</param>
    /// <param name="ahead">Whether it slopes down along the line, or back.</param>
    /// <param name="left">How far its top reaches to the left of the line.</param>
    /// <param name="right">How far it reaches to the right.</param>
    /// <param name="slope">How many metres its sides go out for every metre down.</param>
    /// <param name="bottom">The height at which it ends, under the ground.</param>
    /// <param name="colour">Its colour.</param>
    public static void EndSlope(MeshBuilder mesh, HeightLine line, float at, bool ahead, float left, float right, float slope, float bottom, Color colour)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        ArgumentNullException.ThrowIfNull(line);
        var drop = Math.Max(0, line.HeightAt(at) - bottom);
        var way = line.DirectionAt(at) * (ahead ? 1 : -1);
        var down = (way * drop * 1.5f) + (Vector3.Down * drop);
        var (a, b) = (line.At(at, -left), line.At(at, right));
        mesh.Quad(a, b, b + down, a + down, colour, Vector3.Up);
        mesh.Triangle(a, a + down, line.At(at, -left - (drop * slope), -drop), colour, Vector3.Up);
        mesh.Triangle(b, b + down, line.At(at, right + (drop * slope), -drop), colour, Vector3.Up);
    }

    /// <summary>The upright end of a bank, where a bridge starts.</summary>
    /// <param name="mesh">Where it is added.</param>
    /// <param name="line">The line.</param>
    /// <param name="at">Where along the line the bank ends.</param>
    /// <param name="ahead">Whether the wall looks along the line, or back.</param>
    /// <param name="half">Half the width of the bank's top.</param>
    /// <param name="slope">The slope of its sides.</param>
    /// <param name="bottom">The height at which it ends, under the ground.</param>
    /// <param name="colour">The wall's colour.</param>
    public static void EndWall(MeshBuilder mesh, HeightLine line, float at, bool ahead, float half, float slope, float bottom, Color colour)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        ArgumentNullException.ThrowIfNull(line);
        var out2 = Math.Max(0, line.HeightAt(at) - bottom) * slope;
        var foot = Math.Min(0, bottom - line.HeightAt(at));
        var way = line.DirectionAt(at) * (ahead ? 1 : -1);
        var forward = way * 0.25f;
        var (a, b, c, d) = (line.At(at, -half - out2, foot), line.At(at, -half, 0.05f), line.At(at, half, 0.05f), line.At(at, half + out2, foot));
        mesh.Quad(a + forward, b + forward, c + forward, d + forward, colour, way);
        mesh.Quad(a, b, b + forward, a + forward, colour, Vector3.Up);
        mesh.Quad(b, c, c + forward, b + forward, colour, Vector3.Up);
        mesh.Quad(c, d, d + forward, c + forward, colour, Vector3.Up);
    }

    /// <summary>A flat strip along a part of a line.</summary>
    /// <param name="mesh">Where it is added.</param>
    /// <param name="line">The line.</param>
    /// <param name="from">Where along the line it starts.</param>
    /// <param name="to">Where it ends.</param>
    /// <param name="left">Its left edge, to the right of the line; negative is left.</param>
    /// <param name="right">Its right edge.</param>
    /// <param name="up">How high above the line.</param>
    /// <param name="colour">Its colour.</param>
    public static void Strip(MeshBuilder mesh, HeightLine line, float from, float to, float left, float right, float up, Color colour)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        ArgumentNullException.ThrowIfNull(line);
        var rows = HeightLine.Stations(from, to, 9).Select(s => (Left: line.At(s, left, up), Right: line.At(s, right, up))).ToList();
        for (var i = 0; i + 1 < rows.Count; i++)
        {
            mesh.Quad(rows[i].Left, rows[i + 1].Left, rows[i + 1].Right, rows[i].Right, colour, Vector3.Up);
        }
    }

    /// <summary>A solid with the same outline all along a part of a line: a rail, a girder, the deck of a bridge.</summary>
    /// <param name="mesh">Where it is added.</param>
    /// <param name="line">The line.</param>
    /// <param name="from">Where along the line it starts.</param>
    /// <param name="to">Where it ends.</param>
    /// <param name="left">Its left side, to the right of the line; negative is left.</param>
    /// <param name="right">Its right side.</param>
    /// <param name="low">Its underside, above the line; negative is below.</param>
    /// <param name="high">Its top.</param>
    /// <param name="colour">Its colour.</param>
    /// <param name="step">The longest straight piece.</param>
    public static void Beam(MeshBuilder mesh, HeightLine line, float from, float to, float left, float right, float low, float high, Color colour, float step = 9)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        ArgumentNullException.ThrowIfNull(line);
        var stations = HeightLine.Stations(from, to, step);
        var rows = stations.Select(s => new[] { line.At(s, left, low), line.At(s, left, high), line.At(s, right, high), line.At(s, right, low) }).ToList();
        for (var i = 0; i + 1 < rows.Count; i++)
        {
            var side = Polygons.To3(line.RightAt(stations[i]));
            foreach (var (k, facing) in new[] { (0, -side), (1, Vector3.Up), (2, side), (3, Vector3.Down) })
            {
                var next = (k + 1) % 4;
                mesh.Quad(rows[i][k], rows[i + 1][k], rows[i + 1][next], rows[i][next], colour, facing);
            }
        }

        mesh.Quad(rows[0][0], rows[0][1], rows[0][2], rows[0][3], colour, -line.DirectionAt(from));
        mesh.Quad(rows[^1][0], rows[^1][1], rows[^1][2], rows[^1][3], colour, line.DirectionAt(to));
    }

    /// <summary>A skin over outlines of the same number of points that follow each other: hulls, noses, towers.</summary>
    /// <param name="mesh">Where it is added.</param>
    /// <param name="rings">The outlines.</param>
    /// <param name="colourAt">The colour of the face that starts at a ring and a point of it.</param>
    /// <param name="closed">Whether an outline's last point joins its first.</param>
    public static void Loft(MeshBuilder mesh, IReadOnlyList<Vector3[]> rings, Func<int, int, Color> colourAt, bool closed = true)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        ArgumentNullException.ThrowIfNull(rings);
        ArgumentNullException.ThrowIfNull(colourAt);
        for (var r = 0; r + 1 < rings.Count; r++)
        {
            var middle = (rings[r].Aggregate(Vector3.Zero, (sum, p) => sum + p) / rings[r].Length) + (rings[r + 1].Aggregate(Vector3.Zero, (sum, p) => sum + p) / rings[r + 1].Length);
            for (var i = 0; i < rings[r].Length - (closed ? 0 : 1); i++)
            {
                var j = (i + 1) % rings[r].Length;
                var (a, b, c, d) = (rings[r][i], rings[r + 1][i], rings[r + 1][j], rings[r][j]);
                mesh.Quad(a, b, c, d, colourAt(r, i), ((a + b + c + d) / 4) - (middle / 2));
            }
        }
    }
}
