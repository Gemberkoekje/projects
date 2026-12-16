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
    private readonly List<int> indices = new(8192);

    /// <summary>True until something is added.</summary>
    public bool IsEmpty => indices.Count == 0;

    /// <summary>How many vertices have been added.</summary>
    public int VertexCount => positions.Count;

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
    /// A smooth-shaded triangle: each corner has its own normal, so neighbouring triangles that share corners and
    /// normals shade as one curved surface (W3b's foam crowns). It faces the way its normals point on average.
    /// </summary>
    public void SmoothTriangle(Vector3 a, Vector3 b, Vector3 c, Vector3 na, Vector3 nb, Vector3 nc, Color colour)
    {
        var normal = (b - a).Cross(c - a);
        if (normal.LengthSquared() < 1e-12f)
        {
            return;
        }

        if (normal.Dot(na + nb + nc) < 0)
        {
            (b, c) = (c, b);
            (nb, nc) = (nc, nb);
        }

        var first = positions.Count;
        Add(a, na.Normalized(), colour);
        Add(b, nb.Normalized(), colour);
        Add(c, nc.Normalized(), colour);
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
    /// <returns>False when the polygon couldn't be triangulated.</returns>
    public bool Flat(Vector2[] polygon, float y, Color colour)
    {
        ArgumentNullException.ThrowIfNull(polygon);
        if (polygon.Length < 3)
        {
            return true;
        }

        var triangles = Geometry2D.TriangulatePolygon(polygon);
        for (var i = 0; i + 2 < triangles.Length; i += 3)
        {
            var a = polygon[triangles[i]];
            var b = polygon[triangles[i + 1]];
            var c = polygon[triangles[i + 2]];
            Triangle(new Vector3(a.X, y, a.Y), new Vector3(b.X, y, b.Y), new Vector3(c.X, y, c.Y), colour, Vector3.Up);
        }

        return triangles.Length > 0;
    }

    /// <summary>
    /// A flat, upward-facing polygon whose colour varies over the map: <paramref name="colourAt"/> gives the colour
    /// at each corner. Triangles inside <paramref name="fine"/> are split until no edge is longer than
    /// <paramref name="maxEdge"/>, so the variation is smooth where the camera looks.
    /// </summary>
    /// <returns>False when the polygon couldn't be triangulated.</returns>
    public bool Flat(Vector2[] polygon, float y, Func<Vector2, Color> colourAt, float maxEdge, Rect2 fine)
    {
        ArgumentNullException.ThrowIfNull(polygon);
        ArgumentNullException.ThrowIfNull(colourAt);
        if (polygon.Length < 3)
        {
            return true;
        }

        var triangles = Geometry2D.TriangulatePolygon(polygon);
        for (var i = 0; i + 2 < triangles.Length; i += 3)
        {
            Split(polygon[triangles[i]], polygon[triangles[i + 1]], polygon[triangles[i + 2]], y, colourAt, maxEdge, fine, 0);
        }

        return triangles.Length > 0;
    }

    /// <summary>
    /// A box around <paramref name="centre"/> with half-extent vectors along its three axes. A bevel cuts every
    /// edge at 45°, which catches the low sun and makes the miniature look; the bevel's faces are marked as raised
    /// edges (<see cref="FinishTag.AsEdge"/>), which the scenery shader dry-brushes lighter.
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

        var edge = FinishTag.AsEdge(colour);
        foreach (var s in new[] { -1, 1 })
        {
            foreach (var t in new[] { -1, 1 })
            {
                Quad(P(0, s, t, -1), P(0, s, t, 1), P(1, s, t, 1), P(1, s, t, -1), edge, (ux * s) + (uy * t));
                Quad(P(0, s, -1, t), P(0, s, 1, t), P(2, s, 1, t), P(2, s, -1, t), edge, (ux * s) + (uz * t));
                Quad(P(1, -1, s, t), P(1, 1, s, t), P(2, 1, s, t), P(2, -1, s, t), edge, (uy * s) + (uz * t));
                foreach (var r in new[] { -1, 1 })
                {
                    Triangle(P(0, s, t, r), P(1, s, t, r), P(2, s, t, r), edge, (ux * s) + (uy * t) + (uz * r));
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
    /// with its vertical edges and its top edge bevelled; the bevels are marked as raised edges.
    /// </summary>
    public void Prism(IReadOnlyList<Vector2> footprint, float bottom, float top, float bevel, Color side, Color cap)
    {
        ArgumentNullException.ThrowIfNull(footprint);
        var ring = Polygons.CounterClockwise(footprint);
        var shortest = Enumerable.Range(0, ring.Length).Min(i => ring[i].DistanceTo(ring[(i + 1) % ring.Length]));
        var b = Math.Min(bevel, Math.Min(0.3f * shortest, 0.45f * (top - bottom)));
        var cut = b > 1e-4f ? CutCorners(ring, b) : ring;
        var wallTop = top - Math.Max(b, 0);
        var edge = FinishTag.AsEdge(side);
        for (var i = 0; i < cut.Length; i++)
        {
            var p = cut[i];
            var q = cut[(i + 1) % cut.Length];
            var outward = Polygons.OutwardNormal(p, q);
            var facing = new Vector3(outward.X, 0, outward.Y);
            // With cut corners, every even side is the bevel across a corner.
            var colour = b > 1e-4f && i % 2 == 0 ? edge : side;
            Quad(new Vector3(p.X, bottom, p.Y), new Vector3(q.X, bottom, q.Y), new Vector3(q.X, wallTop, q.Y), new Vector3(p.X, wallTop, p.Y), colour, facing);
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
                    edge,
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
        arrays[(int)Mesh.ArrayType.Index] = indices.ToArray();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        mesh.SurfaceSetMaterial(mesh.GetSurfaceCount() - 1, material);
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

    private void Add(Vector3 position, Vector3 normal, Color colour)
    {
        positions.Add(position);
        normals.Add(normal);
        colours.Add(colour);
    }
}
