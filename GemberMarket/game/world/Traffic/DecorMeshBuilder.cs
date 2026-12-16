using Godot;

namespace GemberMarket.Presentation.World.Traffic;

/// <summary>
/// Builds the decorative road users' meshes (cars, bicycles, people): flat faces like the rest of the town, and
/// smooth rounded tubes and balls for the people (W3b).
/// Each vertex carries a fixed colour and, in its UV, a <see cref="DecorRole"/> (which per-instance colour or light it
/// takes) and a <see cref="DecorLimb"/> (which part swings when walking or pedalling); materials/decor.gdshader reads
/// both. Models face +Z with their origin on the ground under their middle.
/// </summary>
internal sealed class DecorMeshBuilder
{
    private readonly List<Vector3> positions = [];
    private readonly List<Vector3> normals = [];
    private readonly List<Color> colours = [];
    private readonly List<Vector2> tags = [];

    /// <summary>A triangle facing roughly <paramref name="facing"/>.</summary>
    public void Triangle(Vector3 a, Vector3 b, Vector3 c, Vector3 facing, Color colour, DecorRole role, DecorLimb limb = DecorLimb.None)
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
        var linear = colour.SrgbToLinear();
        var tag = new Vector2((float)role, (float)limb);
        foreach (var p in new[] { a, c, b })
        {
            positions.Add(p);
            normals.Add(normal);
            colours.Add(linear);
            tags.Add(tag);
        }
    }

    /// <summary>A flat quad, its corners in order round its edge, facing roughly <paramref name="facing"/>.</summary>
    public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 facing, Color colour, DecorRole role, DecorLimb limb = DecorLimb.None)
    {
        Triangle(a, b, c, facing, colour, role, limb);
        Triangle(a, c, d, facing, colour, role, limb);
    }

    /// <summary>An axis-aligned box between two corners.</summary>
    public void Box(Vector3 min, Vector3 max, Color colour, DecorRole role, DecorLimb limb = DecorLimb.None) =>
        Block(
            (min + max) / 2,
            new Vector3((max.X - min.X) / 2, 0, 0),
            new Vector3(0, (max.Y - min.Y) / 2, 0),
            new Vector3(0, 0, (max.Z - min.Z) / 2),
            colour,
            role,
            limb);

    /// <summary>A box along the line from <paramref name="from"/> to <paramref name="to"/>, like a limb or a tube.</summary>
    public void Beam(Vector3 from, Vector3 to, float halfWidth, float halfDepth, Color colour, DecorRole role, DecorLimb limb = DecorLimb.None)
    {
        var along = to - from;
        var length = along.Length();
        if (length < 1e-4f)
        {
            return;
        }

        var axis = along / length;
        var side = Math.Abs(axis.X) > 0.9f ? Vector3.Forward : Vector3.Right;
        var depth = axis.Cross(side).Normalized();
        var width = depth.Cross(axis).Normalized();
        Block((from + to) / 2, width * halfWidth, axis * (length / 2), depth * halfDepth, colour, role, limb);
    }

    /// <summary>
    /// A convex outline in the side plane (z forward, y up) extruded across the width from x0 to x1: its two ends
    /// in <paramref name="capRole"/>, and each edge's face in the role the edge's index picks from <paramref name="edgeRoles"/>.
    /// </summary>
    public void Profile(IReadOnlyList<Vector2> outline, float x0, float x1, Color colour, DecorRole capRole, Func<int, (Color Colour, DecorRole Role)> edgeRoles)
    {
        ArgumentNullException.ThrowIfNull(outline);
        ArgumentNullException.ThrowIfNull(edgeRoles);

        // Each cap is a fan; each edge's face looks away from the outline's middle.
        Vector3 At(Vector2 p, float x) => new(x, p.Y, p.X);
        var middle = outline.Aggregate(Vector2.Zero, (sum, p) => sum + p) / outline.Count;
        for (var i = 1; i + 1 < outline.Count; i++)
        {
            Triangle(At(outline[0], x1), At(outline[i], x1), At(outline[i + 1], x1), Vector3.Right, colour, capRole);
            Triangle(At(outline[0], x0), At(outline[i], x0), At(outline[i + 1], x0), Vector3.Left, colour, capRole);
        }

        for (var i = 0; i < outline.Count; i++)
        {
            var p = outline[i];
            var q = outline[(i + 1) % outline.Count];
            var edge = q - p;
            var outward = new Vector2(-edge.Y, edge.X);
            if (outward.Dot(((p + q) / 2) - middle) < 0)
            {
                outward = -outward;
            }

            var (edgeColour, role) = edgeRoles(i);
            Quad(At(p, x0), At(q, x0), At(q, x1), At(p, x1), new Vector3(0, outward.Y, outward.X), edgeColour, role);
        }
    }

    /// <summary>A cylinder along X, as for a wheel: <paramref name="segments"/> sides, closed at both ends.</summary>
    public void Wheel(Vector3 centre, float radius, float width, int segments, Color colour, DecorRole role)
    {
        var half = width / 2;
        for (var i = 0; i < segments; i++)
        {
            var a0 = Mathf.Tau * i / segments;
            var a1 = Mathf.Tau * (i + 1) / segments;
            var p0 = new Vector3(0, Mathf.Sin(a0) * radius, Mathf.Cos(a0) * radius);
            var p1 = new Vector3(0, Mathf.Sin(a1) * radius, Mathf.Cos(a1) * radius);
            var l = new Vector3(-half, 0, 0);
            var r = new Vector3(half, 0, 0);
            Quad(centre + p0 + r, centre + p1 + r, centre + p1 + l, centre + p0 + l, p0 + p1, colour, role);
            Triangle(centre + r, centre + p1 + r, centre + p0 + r, Vector3.Right, colour, role);
            Triangle(centre + l, centre + p0 + l, centre + p1 + l, Vector3.Left, colour, role);
        }
    }

    /// <summary>
    /// A rounded tube from <paramref name="from"/> to <paramref name="to"/> with smooth normals, like a painted
    /// figure's limb or body (W3b): an elliptical section (X: across, Y: front to back) that tapers from one end to
    /// the other, its ends domed inside the two points.
    /// </summary>
    public void Tube(Vector3 from, Vector3 to, Vector2 radiusFrom, Vector2 radiusTo, int sides, Color colour, DecorRole role, DecorLimb limb = DecorLimb.None)
    {
        var along = to - from;
        var length = along.Length();
        if (length < 1e-4f)
        {
            return;
        }

        var axis = along / length;
        var side = Math.Abs(axis.X) > 0.9f ? Vector3.Forward : Vector3.Right;
        var depth = axis.Cross(side).Normalized();
        var width = depth.Cross(axis).Normalized();
        var domeFrom = Math.Min(0.45f * (radiusFrom.X + radiusFrom.Y) / 2, length / 3);
        var domeTo = Math.Min(0.45f * (radiusTo.X + radiusTo.Y) / 2, length / 3);

        // Rings from one end to the other: (centre, radii, how far the normal leans along the axis).
        var rings = new (Vector3 Centre, Vector2 Radius, float Lean)[]
        {
            (from + (axis * domeFrom * 0.35f), radiusFrom * 0.7f, -0.7f),
            (from + (axis * domeFrom), radiusFrom, 0f),
            (to - (axis * domeTo), radiusTo, 0f),
            (to - (axis * domeTo * 0.35f), radiusTo * 0.7f, 0.7f),
        };
        (Vector3 Point, Vector3 Normal) At(int ring, int i)
        {
            var angle = Mathf.Tau * i / sides;
            var (centre, radius, lean) = rings[ring];
            var across = (width * Mathf.Cos(angle) * radius.X) + (depth * Mathf.Sin(angle) * radius.Y);
            var outward = ((width * Mathf.Cos(angle) / radius.X) + (depth * Mathf.Sin(angle) / radius.Y)).Normalized();
            return (centre + across, (outward + (axis * lean)).Normalized());
        }

        for (var ring = 0; ring + 1 < rings.Length; ring++)
        {
            for (var i = 0; i < sides; i++)
            {
                var a = At(ring, i);
                var b = At(ring, i + 1);
                var c = At(ring + 1, i + 1);
                var d = At(ring + 1, i);
                SmoothTriangle(a, b, c, colour, role, limb);
                SmoothTriangle(a, c, d, colour, role, limb);
            }
        }

        for (var i = 0; i < sides; i++)
        {
            SmoothTriangle((from, -axis), At(0, i + 1), At(0, i), colour, role, limb);
            SmoothTriangle((to, axis), At(rings.Length - 1, i), At(rings.Length - 1, i + 1), colour, role, limb);
        }
    }

    /// <summary>An ellipsoid with smooth normals, as for a painted figure's head, hair, hand or shoe (W3b).</summary>
    public void Ball(Vector3 centre, Vector3 radius, int segments, int rings, Color colour, DecorRole role, DecorLimb limb = DecorLimb.None)
    {
        (Vector3 Point, Vector3 Normal) At(int ring, int i)
        {
            var polar = Mathf.Pi * ring / rings;
            var angle = Mathf.Tau * i / segments;
            var unit = new Vector3(Mathf.Sin(polar) * Mathf.Cos(angle), Mathf.Cos(polar), Mathf.Sin(polar) * Mathf.Sin(angle));
            var normal = new Vector3(unit.X / radius.X, unit.Y / radius.Y, unit.Z / radius.Z).Normalized();
            return (centre + (unit * radius), normal);
        }

        for (var ring = 0; ring < rings; ring++)
        {
            for (var i = 0; i < segments; i++)
            {
                var a = At(ring, i);
                var b = At(ring, i + 1);
                var c = At(ring + 1, i + 1);
                var d = At(ring + 1, i);
                if (ring > 0)
                {
                    SmoothTriangle(a, b, c, colour, role, limb);
                }

                if (ring + 1 < rings)
                {
                    SmoothTriangle(a, c, d, colour, role, limb);
                }
            }
        }
    }

    /// <summary>The finished mesh: one surface with positions, normals, colours and tags.</summary>
    public ArrayMesh Commit()
    {
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = positions.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = normals.ToArray();
        arrays[(int)Mesh.ArrayType.Color] = colours.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV] = tags.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    // A triangle with a normal at each corner, wound so it faces the way its normals do.
    private void SmoothTriangle((Vector3 Point, Vector3 Normal) a, (Vector3 Point, Vector3 Normal) b, (Vector3 Point, Vector3 Normal) c, Color colour, DecorRole role, DecorLimb limb)
    {
        var face = (b.Point - a.Point).Cross(c.Point - a.Point);
        if (face.LengthSquared() < 1e-14f)
        {
            return;
        }

        if (face.Dot(a.Normal + b.Normal + c.Normal) < 0)
        {
            (b, c) = (c, b);
        }

        var linear = colour.SrgbToLinear();
        var tag = new Vector2((float)role, (float)limb);
        foreach (var (point, normal) in new[] { a, c, b })
        {
            positions.Add(point);
            normals.Add(normal);
            colours.Add(linear);
            tags.Add(tag);
        }
    }

    // A box from its centre and three half-axes (any orthogonal set): six faces facing out.
    private void Block(Vector3 centre, Vector3 hx, Vector3 hy, Vector3 hz, Color colour, DecorRole role, DecorLimb limb)
    {
        Vector3 Corner(int x, int y, int z) => centre + (hx * x) + (hy * y) + (hz * z);
        var faces = new (Vector3 Normal, Vector3 A, Vector3 B, Vector3 C, Vector3 D)[]
        {
            (hx, Corner(1, -1, -1), Corner(1, 1, -1), Corner(1, 1, 1), Corner(1, -1, 1)),
            (-hx, Corner(-1, -1, 1), Corner(-1, 1, 1), Corner(-1, 1, -1), Corner(-1, -1, -1)),
            (hy, Corner(-1, 1, -1), Corner(-1, 1, 1), Corner(1, 1, 1), Corner(1, 1, -1)),
            (-hy, Corner(-1, -1, 1), Corner(-1, -1, -1), Corner(1, -1, -1), Corner(1, -1, 1)),
            (hz, Corner(1, -1, 1), Corner(1, 1, 1), Corner(-1, 1, 1), Corner(-1, -1, 1)),
            (-hz, Corner(-1, -1, -1), Corner(-1, 1, -1), Corner(1, 1, -1), Corner(1, -1, -1)),
        };
        foreach (var (normal, a, b, c, d) in faces)
        {
            Quad(a, b, c, d, normal, colour, role, limb);
        }
    }
}
