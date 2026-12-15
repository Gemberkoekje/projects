using Godot;

namespace GemberMarket.Presentation.World.Geometry;

/// <summary>Roof-like solids shared by buildings and gates.</summary>
internal static class Shapes
{
    /// <summary>
    /// A pitched roof over a rectangle: the ridge runs along <paramref name="ridge"/> through the centre, the eaves
    /// lie <paramref name="halfAcross"/> to either side at <paramref name="eaveY"/>. The roof has a thin edge so it
    /// doesn't look like paper, and triangular gable ends in <paramref name="endColour"/>.
    /// </summary>
    public static void PitchedRoof(
        MeshBuilder mesh,
        Vector3 centre,
        Vector3 ridge,
        float halfLength,
        Vector3 across,
        float halfAcross,
        float eaveY,
        float ridgeY,
        Color colour,
        Color endColour,
        bool ends = true)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        var r = ridge * halfLength;
        var a = across * halfAcross;
        var baseCentre = new Vector3(centre.X, eaveY, centre.Z);
        var top = new Vector3(centre.X, ridgeY, centre.Z);
        foreach (var side in new[] { -1f, 1f })
        {
            var eave = baseCentre + (a * side);
            var facing = (across * side) + Vector3.Up;
            mesh.Quad(eave - r, eave + r, top + r, top - r, colour, facing);
            var edge = Vector3.Down * 0.16f;
            mesh.Quad(eave - r, eave + r, eave + r + edge, eave - r + edge, colour, across * side);
        }

        if (ends)
        {
            foreach (var end in new[] { -1f, 1f })
            {
                mesh.Triangle(baseCentre - a + (r * end), baseCentre + a + (r * end), top + (r * end), endColour, ridge * end);
            }
        }
    }

    /// <summary>A four-sided pyramid (a tower's spire) over a square base centred at <paramref name="baseCentre"/>.</summary>
    public static void Pyramid(MeshBuilder mesh, Vector3 baseCentre, Vector3 axisX, Vector3 axisZ, float half, float height, Color colour)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        var apex = baseCentre + (Vector3.Up * height);
        var corners = new[]
        {
            baseCentre + ((-axisX - axisZ) * half),
            baseCentre + ((axisX - axisZ) * half),
            baseCentre + ((axisX + axisZ) * half),
            baseCentre + ((-axisX + axisZ) * half),
        };
        for (var i = 0; i < 4; i++)
        {
            var a = corners[i];
            var b = corners[(i + 1) % 4];
            var outward = (((a + b) / 2) - baseCentre).Normalized() + (Vector3.Up * 0.3f);
            mesh.Triangle(a, b, apex, colour, outward);
        }
    }
}
