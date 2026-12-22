using Godot;

namespace GemberMarket.Presentation.World.Geometry;

/// <summary>
/// Collects flat-shaded, vertex-coloured triangles for one surface of a generated mesh. Every face is given
/// the direction it should face and is wound to match, so callers never think about winding (Godot's front
/// faces are clockwise). Parts of many buildings go into one builder, so a lot row is one draw call per material.
/// </summary>
internal sealed class MeshBuilder
{
    private readonly List<Vector3> positions = new(4096);
    private readonly List<Vector3> normals = new(4096);
    private readonly List<Color> colours = new(4096);
    private readonly List<Vector2> coordinates = new(4096);
    private readonly List<int> indices = new(8192);
    private SurfaceKind surface = SurfaceKind.None;

    /// <summary>True until something is added.</summary>
    public bool IsEmpty => indices.Count == 0;

    /// <summary>How many vertices have been added.</summary>
    public int VertexCount => positions.Count;

    /// <summary>
    /// Makes everything added until the returned scope is disposed of one material, for the surface shader's
    /// pattern. Scopes nest; outside any scope faces are <see cref="SurfaceKind.None"/>.
    /// </summary>
    public SurfaceScope On(SurfaceKind kind)
    {
        var scope = new SurfaceScope(this, surface);
        surface = kind;
        return scope;
    }

    /// <summary>
    /// A small two-sided tuft of leaves: a rectangle with half axes <paramref name="a"/> and <paramref name="b"/>,
    /// which the foliage shader cuts into leaves. It is lit as if it faced <paramref name="normal"/>, so a crown of
    /// tufts shades as one soft shape.
    /// </summary>
    public void Leaf(Vector3 centre, Vector3 a, Vector3 b, Vector3 normal, Color colour)
    {
        var first = positions.Count;
        Add(centre - a - b, normal, colour, new Vector2(0, 0));
        Add(centre + a - b, normal, colour, new Vector2(1, 0));
        Add(centre + a + b, normal, colour, new Vector2(1, 1));
        Add(centre - a + b, normal, colour, new Vector2(0, 1));
        indices.AddRange([first, first + 1, first + 2, first, first + 2, first + 3]);
    }

    /// <summary>
    /// A pane of glass in a facade frame, with texture coordinates 0-1 across and up it for the glass shader and
    /// its colour as the shader's parameters.
    /// </summary>
    public void Pane(FacadeFrame frame, float u0, float u1, float v0, float v1, float n, Color parameters)
    {
        var first = positions.Count;
        Add(frame.At(u0, v0, n), frame.N, parameters, new Vector2(0, 0));
        Add(frame.At(u1, v0, n), frame.N, parameters, new Vector2(1, 0));
        Add(frame.At(u1, v1, n), frame.N, parameters, new Vector2(1, 1));
        Add(frame.At(u0, v1, n), frame.N, parameters, new Vector2(0, 1));
        indices.AddRange(
            (frame.At(u1, v0, n) - frame.At(u0, v0, n)).Cross(Vector3.Up).Dot(frame.N) > 0
                ? [first, first + 2, first + 1, first, first + 3, first + 2]
                : [first, first + 1, first + 2, first, first + 2, first + 3]);
    }

    /// <summary>A square bar from one point to another: posts, rails, bicycle tubes.</summary>
    public void Bar(Vector3 from, Vector3 to, float half, Color colour)
    {
        var axis = to - from;
        if (axis.LengthSquared() < 1e-10f)
        {
            return;
        }

        var direction = axis.Normalized();
        var side = direction.Cross(Math.Abs(direction.Y) > 0.9f ? Vector3.Right : Vector3.Up).Normalized();
        Box((from + to) / 2, side * half, axis / 2, direction.Cross(side) * half, colour);
    }

    /// <summary>A triangle facing roughly <paramref name="facing"/>.</summary>
    public void Triangle(Vector3 a, Vector3 b, Vector3 c, Color colour, Vector3 facing)
    {
        var normal = (b - a).Cross(c - a);
        if (normal.LengthSquared() < 1e-12f)
        {
            return;
        }

        if (normal.Dot(facing) < 0)
        {
            (b, c) = (c, b);
            normal = -normal;
        }

        normal = normal.Normalized();
        var first = positions.Count;
        Add(a, normal, colour);
        Add(b, normal, colour);
        Add(c, normal, colour);
        indices.Add(first);
        indices.Add(first + 2);
        indices.Add(first + 1);
    }

    /// <summary>
    /// An upward-facing triangle of a hilly surface, shaded smoothly: each corner has the normal and the colour of the
    /// whole surface there.
    /// </summary>
    public void Smooth((Vector3 At, Vector3 Normal, Color Colour) a, (Vector3 At, Vector3 Normal, Color Colour) b, (Vector3 At, Vector3 Normal, Color Colour) c)
    {
        if ((b.At - a.At).Cross(c.At - a.At).Y < 0)
        {
            (b, c) = (c, b);
        }

        var first = positions.Count;
        Add(a.At, a.Normal, a.Colour);
        Add(b.At, b.Normal, b.Colour);
        Add(c.At, c.Normal, c.Colour);
        indices.Add(first);
        indices.Add(first + 2);
        indices.Add(first + 1);
    }

    /// <summary>A quad with its corners in order around its edge, facing roughly <paramref name="facing"/>.</summary>
    public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color colour, Vector3 facing)
    {
        var normal = (c - a).Cross(d - b);
        if (normal.LengthSquared() < 1e-12f)
        {
            return;
        }

        if (normal.Dot(facing) < 0)
        {
            (b, d) = (d, b);
            normal = -normal;
        }

        normal = normal.Normalized();
        var first = positions.Count;
        Add(a, normal, colour);
        Add(b, normal, colour);
        Add(c, normal, colour);
        Add(d, normal, colour);
        indices.Add(first);
        indices.Add(first + 2);
        indices.Add(first + 1);
        indices.Add(first);
        indices.Add(first + 3);
        indices.Add(first + 2);
    }

    /// <summary>A flat, upward-facing polygon on the map (x east, y south) at height <paramref name="y"/>.</summary>
    /// <returns>False when the polygon couldn't be triangulated; nothing is added then.</returns>
    public bool Flat(Vector2[] polygon, float y, Color colour)
    {
        ArgumentNullException.ThrowIfNull(polygon);
        if (polygon.Length < 3)
        {
            return true;
        }

        if (!TryTriangulate(polygon, out var triangles))
        {
            return false;
        }

        for (var i = 0; i + 2 < triangles.Length; i += 3)
        {
            var a = polygon[triangles[i]];
            var b = polygon[triangles[i + 1]];
            var c = polygon[triangles[i + 2]];
            Triangle(new Vector3(a.X, y, a.Y), new Vector3(b.X, y, b.Y), new Vector3(c.X, y, c.Y), colour, Vector3.Up);
        }

        return true;
    }

    /// <summary>
    /// A flat, upward-facing polygon whose colour varies over the map: <paramref name="colourAt"/> gives the colour
    /// at each corner. Triangles inside <paramref name="fine"/> are split until no edge is longer than
    /// <paramref name="maxEdge"/>, so the variation is smooth where the camera looks.
    /// </summary>
    /// <returns>False when the polygon couldn't be triangulated; nothing is added then.</returns>
    public bool Flat(Vector2[] polygon, float y, Func<Vector2, Color> colourAt, float maxEdge, Rect2 fine)
    {
        ArgumentNullException.ThrowIfNull(polygon);
        ArgumentNullException.ThrowIfNull(colourAt);
        if (polygon.Length < 3)
        {
            return true;
        }

        if (!TryTriangulate(polygon, out var triangles))
        {
            return false;
        }

        for (var i = 0; i + 2 < triangles.Length; i += 3)
        {
            Split(polygon[triangles[i]], polygon[triangles[i + 1]], polygon[triangles[i + 2]], y, colourAt, maxEdge, fine, 0);
        }

        return true;
    }

    // Godot's triangulation of an outline that touches itself can come back with triangles missing and no error, so
    // they have to add up to the whole polygon.
    private static bool TryTriangulate(Vector2[] polygon, out int[] triangles)
    {
        triangles = Geometry2D.TriangulatePolygon(polygon);
        var covered = 0f;
        for (var i = 0; i + 2 < triangles.Length; i += 3)
        {
            var (a, b, c) = (polygon[triangles[i]], polygon[triangles[i + 1]], polygon[triangles[i + 2]]);
            covered += Math.Abs((b - a).Cross(c - a)) / 2;
        }

        var whole = Math.Abs(Polygons.SignedArea(polygon));
        return triangles.Length > 0 && Math.Abs(covered - whole) <= 0.05f + (whole * 0.002f);
    }

    /// <summary>
    /// A box around <paramref name="centre"/> with half-extent vectors along its three axes. A bevel cuts every
    /// edge at 45°, which catches the low sun and makes the miniature look.
    /// </summary>
    public void Box(Vector3 centre, Vector3 halfX, Vector3 halfY, Vector3 halfZ, Color colour, float bevel = 0)
    {
        var hx = halfX.Length();
        var hy = halfY.Length();
        var hz = halfZ.Length();
        if (hx < 1e-5f || hy < 1e-5f || hz < 1e-5f)
        {
            return;
        }

        var ux = halfX / hx;
        var uy = halfY / hy;
        var uz = halfZ / hz;
        var b = Math.Min(bevel, 0.45f * Math.Min(hx, Math.Min(hy, hz)));
        if (b <= 1e-4f)
        {
            PlainBox(centre, halfX, halfY, halfZ, colour);
            return;
        }

        Vector3 P(int axis, int sx, int sy, int sz) =>
            centre
            + (ux * sx * (axis == 0 ? hx : hx - b))
            + (uy * sy * (axis == 1 ? hy : hy - b))
            + (uz * sz * (axis == 2 ? hz : hz - b));

        foreach (var s in new[] { -1, 1 })
        {
            Quad(P(0, s, -1, -1), P(0, s, 1, -1), P(0, s, 1, 1), P(0, s, -1, 1), colour, ux * s);
            Quad(P(1, -1, s, -1), P(1, 1, s, -1), P(1, 1, s, 1), P(1, -1, s, 1), colour, uy * s);
            Quad(P(2, -1, -1, s), P(2, 1, -1, s), P(2, 1, 1, s), P(2, -1, 1, s), colour, uz * s);
        }

        foreach (var s in new[] { -1, 1 })
        {
            foreach (var t in new[] { -1, 1 })
            {
                Quad(P(0, s, t, -1), P(0, s, t, 1), P(1, s, t, 1), P(1, s, t, -1), colour, (ux * s) + (uy * t));
                Quad(P(0, s, -1, t), P(0, s, 1, t), P(2, s, 1, t), P(2, s, -1, t), colour, (ux * s) + (uz * t));
                Quad(P(1, -1, s, t), P(1, 1, s, t), P(2, 1, s, t), P(2, -1, s, t), colour, (uy * s) + (uz * t));
                foreach (var r in new[] { -1, 1 })
                {
                    Triangle(P(0, s, t, r), P(1, s, t, r), P(2, s, t, r), colour, (ux * s) + (uy * t) + (uz * r));
                }
            }
        }
    }

    /// <summary>A box in a facade frame, from u0 to u1 along, v0 to v1 up and n0 to n1 out.</summary>
    public void Box(FacadeFrame frame, float u0, float u1, float v0, float v1, float n0, float n1, Color colour, float bevel = 0)
    {
        var centre = frame.At((u0 + u1) / 2, (v0 + v1) / 2, (n0 + n1) / 2);
        Box(centre, frame.U * ((u1 - u0) / 2), Vector3.Up * ((v1 - v0) / 2), frame.N * ((n1 - n0) / 2), colour, bevel);
    }

    /// <summary>A rectangle in a facade frame at depth n, facing out of the frame.</summary>
    public void Panel(FacadeFrame frame, float u0, float u1, float v0, float v1, float n, Color colour) =>
        Quad(frame.At(u0, v0, n), frame.At(u1, v0, n), frame.At(u1, v1, n), frame.At(u0, v1, n), colour, frame.N);

    /// <summary>
    /// A vertical prism over a convex footprint on the map, from <paramref name="bottom"/> to <paramref name="top"/>,
    /// with its vertical edges and its top edge bevelled.
    /// </summary>
    public void Prism(IReadOnlyList<Vector2> footprint, float bottom, float top, float bevel, Color side, Color cap) =>
        Prism(footprint, bottom, top, bevel, side, cap, []);

    /// <summary>The same with doorways, from the bottom up; at most one in a wall.</summary>
    public void Prism(IReadOnlyList<Vector2> footprint, float bottom, float top, float bevel, Color side, Color cap, IReadOnlyList<WallHole> holes)
    {
        ArgumentNullException.ThrowIfNull(footprint);
        ArgumentNullException.ThrowIfNull(holes);
        var ring = Polygons.CounterClockwise(footprint);
        var shortest = Enumerable.Range(0, ring.Length).Min(i => ring[i].DistanceTo(ring[(i + 1) % ring.Length]));
        var b = Math.Min(bevel, Math.Min(0.3f * shortest, 0.45f * (top - bottom)));
        var cut = b > 1e-4f ? CutCorners(ring, b) : ring;
        var wallTop = top - Math.Max(b, 0);
        for (var i = 0; i < cut.Length; i++)
        {
            var p = cut[i];
            var q = cut[(i + 1) % cut.Length];
            var outward = Polygons.OutwardNormal(p, q);
            var facing = new Vector3(outward.X, 0, outward.Y);
            var hole = holes.FirstOrDefault(h => facing.Dot(h.Frame.N) > 0.999f);
            foreach (var (from, to, low) in hole.WallPieces(p, q, facing, bottom))
            {
                Quad(new Vector3(from.X, low, from.Y), new Vector3(to.X, low, to.Y), new Vector3(to.X, wallTop, to.Y), new Vector3(from.X, wallTop, from.Y), side, facing);
            }
        }

        var lid = cut;
        if (b > 1e-4f)
        {
            lid = Polygons.InsetConvex(cut, b);
            for (var i = 0; i < cut.Length; i++)
            {
                var j = (i + 1) % cut.Length;
                var outward = Polygons.OutwardNormal(cut[i], cut[j]);
                var facing = new Vector3(outward.X, 1, outward.Y);
                Quad(
                    new Vector3(cut[i].X, wallTop, cut[i].Y),
                    new Vector3(cut[j].X, wallTop, cut[j].Y),
                    new Vector3(lid[j].X, top, lid[j].Y),
                    new Vector3(lid[i].X, top, lid[i].Y),
                    side,
                    facing);
            }
        }

        for (var i = 1; i + 1 < lid.Length; i++)
        {
            Triangle(new Vector3(lid[0].X, top, lid[0].Y), new Vector3(lid[i].X, top, lid[i].Y), new Vector3(lid[i + 1].X, top, lid[i + 1].Y), cap, Vector3.Up);
        }
    }

    /// <summary>
    /// A flat shape drawn in a facade frame's (u, v) plane and pushed out of it from n0 to n1: gables, arches,
    /// the sides of bridges. The shape is a simple polygon and may be concave.
    /// </summary>
    public void Extrude(FacadeFrame frame, Vector2[] shape, float n0, float n1, Color colour, bool backFace = true)
    {
        ArgumentNullException.ThrowIfNull(shape);
        if (shape.Length < 3)
        {
            return;
        }

        var triangles = Geometry2D.TriangulatePolygon(shape);
        for (var i = 0; i + 2 < triangles.Length; i += 3)
        {
            var a = shape[triangles[i]];
            var b = shape[triangles[i + 1]];
            var c = shape[triangles[i + 2]];
            Triangle(frame.At(a.X, a.Y, n1), frame.At(b.X, b.Y, n1), frame.At(c.X, c.Y, n1), colour, frame.N);
            if (backFace)
            {
                Triangle(frame.At(a.X, a.Y, n0), frame.At(b.X, b.Y, n0), frame.At(c.X, c.Y, n0), colour, -frame.N);
            }
        }

        var clockwise = Polygons.SignedArea(shape) < 0;
        for (var i = 0; i < shape.Length; i++)
        {
            var p = shape[i];
            var q = shape[(i + 1) % shape.Length];
            var edge = q - p;
            if (edge.LengthSquared() < 1e-8f)
            {
                continue;
            }

            var outward = clockwise ? new Vector2(-edge.Y, edge.X) : new Vector2(edge.Y, -edge.X);
            var facing = (frame.U * outward.X) + (Vector3.Up * outward.Y);
            Quad(frame.At(p.X, p.Y, n0), frame.At(q.X, q.Y, n0), frame.At(q.X, q.Y, n1), frame.At(p.X, p.Y, n1), colour, facing);
        }
    }

    /// <summary>Adds everything another builder collected, scaled about a point.</summary>
    /// <param name="other">The builder to copy from.</param>
    /// <param name="origin">The point that stays where it is.</param>
    /// <param name="scale">The scale.</param>
    public void Append(MeshBuilder other, Vector3 origin, float scale)
    {
        ArgumentNullException.ThrowIfNull(other);
        var first = positions.Count;
        positions.AddRange(other.positions.Select(p => origin + ((p - origin) * scale)));
        normals.AddRange(other.normals);
        colours.AddRange(other.colours);
        coordinates.AddRange(other.coordinates);
        indices.AddRange(other.indices.Select(i => first + i));
    }

    /// <summary>Adds what was collected to a mesh as one surface with the material; does nothing when empty.</summary>
    public void CommitTo(ArrayMesh mesh, Material material)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        if (IsEmpty)
        {
            return;
        }

        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = positions.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = normals.ToArray();
        arrays[(int)Mesh.ArrayType.Color] = colours.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV] = coordinates.ToArray();
        arrays[(int)Mesh.ArrayType.Index] = indices.ToArray();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        mesh.SurfaceSetMaterial(mesh.GetSurfaceCount() - 1, material);
    }

    /// <summary>
    /// The same triangles in one builder per square of the map, by where each triangle's middle lies, so squares
    /// out of the picture needn't be drawn.
    /// </summary>
    /// <param name="side">The side of a square, in metres.</param>
    public Dictionary<(int X, int Z), MeshBuilder> InSquares(float side)
    {
        var squares = new Dictionary<(int X, int Z), MeshBuilder>();
        var moved = new Dictionary<(MeshBuilder Into, int Index), int>();
        for (var i = 0; i + 2 < indices.Count; i += 3)
        {
            var middle = (positions[indices[i]] + positions[indices[i + 1]] + positions[indices[i + 2]]) / 3;
            var key = ((int)MathF.Floor(middle.X / side), (int)MathF.Floor(middle.Z / side));
            if (!squares.TryGetValue(key, out var into))
            {
                into = new MeshBuilder();
                squares.Add(key, into);
            }

            for (var corner = 0; corner < 3; corner++)
            {
                var index = indices[i + corner];
                if (!moved.TryGetValue((into, index), out var at))
                {
                    at = into.positions.Count;
                    moved.Add((into, index), at);
                    into.positions.Add(positions[index]);
                    into.normals.Add(normals[index]);
                    into.colours.Add(colours[index]);
                    into.coordinates.Add(coordinates[index]);
                }

                into.indices.Add(at);
            }
        }

        return squares;
    }

    private static Vector2[] CutCorners(Vector2[] ring, float bevel)
    {
        var cut = new Vector2[ring.Length * 2];
        for (var i = 0; i < ring.Length; i++)
        {
            var p = ring[i];
            var previous = ring[(i + ring.Length - 1) % ring.Length];
            var next = ring[(i + 1) % ring.Length];
            cut[2 * i] = p + ((previous - p).Normalized() * bevel);
            cut[(2 * i) + 1] = p + ((next - p).Normalized() * bevel);
        }

        return cut;
    }

    private void PlainBox(Vector3 centre, Vector3 halfX, Vector3 halfY, Vector3 halfZ, Color colour)
    {
        foreach (var s in new[] { -1f, 1f })
        {
            var x = centre + (halfX * s);
            Quad(x - halfY - halfZ, x + halfY - halfZ, x + halfY + halfZ, x - halfY + halfZ, colour, halfX * s);
            var y = centre + (halfY * s);
            Quad(y - halfX - halfZ, y + halfX - halfZ, y + halfX + halfZ, y - halfX + halfZ, colour, halfY * s);
            var z = centre + (halfZ * s);
            Quad(z - halfX - halfY, z + halfX - halfY, z + halfX + halfY, z - halfX + halfY, colour, halfZ * s);
        }
    }

    private void Split(Vector2 a, Vector2 b, Vector2 c, float y, Func<Vector2, Color> colourAt, float maxEdge, Rect2 fine, int depth)
    {
        var ab = a.DistanceSquaredTo(b);
        var bc = b.DistanceSquaredTo(c);
        var ca = c.DistanceSquaredTo(a);
        var longest = Math.Max(ab, Math.Max(bc, ca));
        var bounds = new Rect2(a, Vector2.Zero).Expand(b).Expand(c);
        if (longest > maxEdge * maxEdge && depth < 24 && fine.Intersects(bounds))
        {
            // Halve across the longest edge. A neighbour that is not split has the new corner on its edge, and the
            // ground is flat, so no gap opens.
            if (longest == ab)
            {
                var m = (a + b) / 2;
                Split(a, m, c, y, colourAt, maxEdge, fine, depth + 1);
                Split(m, b, c, y, colourAt, maxEdge, fine, depth + 1);
            }
            else if (longest == bc)
            {
                var m = (b + c) / 2;
                Split(a, b, m, y, colourAt, maxEdge, fine, depth + 1);
                Split(a, m, c, y, colourAt, maxEdge, fine, depth + 1);
            }
            else
            {
                var m = (c + a) / 2;
                Split(a, b, m, y, colourAt, maxEdge, fine, depth + 1);
                Split(m, b, c, y, colourAt, maxEdge, fine, depth + 1);
            }

            return;
        }

        var pa = new Vector3(a.X, y, a.Y);
        var pb = new Vector3(b.X, y, b.Y);
        var pc = new Vector3(c.X, y, c.Y);
        var normal = (pb - pa).Cross(pc - pa);
        if (normal.LengthSquared() < 1e-12f)
        {
            return;
        }

        if (normal.Y < 0)
        {
            (pb, pc) = (pc, pb);
            (b, c) = (c, b);
        }

        var first = positions.Count;
        Add(pa, Vector3.Up, colourAt(a));
        Add(pb, Vector3.Up, colourAt(b));
        Add(pc, Vector3.Up, colourAt(c));
        indices.Add(first);
        indices.Add(first + 2);
        indices.Add(first + 1);
    }

    private void Add(Vector3 position, Vector3 normal, Color colour, Vector2 coordinate = default)
    {
        positions.Add(position);
        normals.Add(normal);
        colours.Add(new Color(colour, (int)surface / 255f));
        coordinates.Add(coordinate);
    }

    /// <summary>Puts a builder's surface kind back when disposed; from <see cref="On"/>.</summary>
    public readonly ref struct SurfaceScope
    {
        private readonly MeshBuilder builder;
        private readonly SurfaceKind before;

        /// <summary>A scope that restores <paramref name="before"/>.</summary>
        public SurfaceScope(MeshBuilder builder, SurfaceKind before)
        {
            this.builder = builder;
            this.before = before;
        }

        /// <summary>Restores the kind from before the scope.</summary>
        public void Dispose() => builder.surface = before;
    }
}
