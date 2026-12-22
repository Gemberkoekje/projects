using GemberMarket.Presentation.World.Geometry;
using Godot;

namespace GemberMarket.Presentation.World.Streets;

/// <summary>
/// Draws one thing many times over the map. The copies are grouped in squares, one MultiMesh each, so squares
/// out of the picture cost nothing, and a square further away is drawn with a simpler mesh.
/// </summary>
internal static class Scatter
{
    /// <summary>The side of the squares when nothing else is asked for, in metres.</summary>
    public const float Square = 160;

    /// <summary>A mesh without simpler versions, drawn up to a distance.</summary>
    public static void Add(Node3D parent, string name, MeshBuilder mesh, Material material, List<Transform3D> places, List<Color> colours, float upTo = 0, float side = Square) =>
        Add(parent, name, [new Detail(mesh, upTo)], material, places, colours, side);

    /// <summary>
    /// A mesh with simpler versions for further away, finest first. Each casts the shadow of the next simpler one:
    /// a shadow shows only the outline, and every shadow is drawn several times.
    /// </summary>
    /// <param name="parent">The node the copies are added to.</param>
    /// <param name="name">What they are, for the scene tree.</param>
    /// <param name="details">The versions, each with the distance it is drawn up to.</param>
    /// <param name="material">The material of every version.</param>
    /// <param name="places">Where each copy stands.</param>
    /// <param name="colours">Each copy's colour, or empty when the mesh has its own.</param>
    /// <param name="side">The side of the squares they are grouped in, in metres; small for what is drawn only from close by.</param>
    /// <param name="shadows">Whether they cast shadows; not worth it for blades and flowers that stand close together.</param>
    public static void Add(Node3D parent, string name, IReadOnlyList<Detail> details, Material material, List<Transform3D> places, List<Color> colours, float side = Square, bool shadows = true)
    {
        ArgumentNullException.ThrowIfNull(parent);
        ArgumentNullException.ThrowIfNull(details);
        ArgumentNullException.ThrowIfNull(places);
        ArgumentNullException.ThrowIfNull(colours);
        if (places.Count == 0)
        {
            return;
        }

        var meshes = new ArrayMesh[details.Count];
        for (var i = 0; i < meshes.Length; i++)
        {
            meshes[i] = new ArrayMesh();
            details[i].Mesh.CommitTo(meshes[i], material);
        }

        var all = new Node3D { Name = name };
        parent.AddChild(all);
        foreach (var square in Enumerable.Range(0, places.Count).GroupBy(i => SquareOf(places[i], side)))
        {
            var from = 0f;
            for (var i = 0; i < meshes.Length; i++)
            {
                var copies = Copies(meshes[i], [.. square], places, colours);
                var simpler = Math.Min(i + 1, meshes.Length - 1);
                if (!shadows)
                {
                    AddSquare(all, copies, from, details[i].UpTo, GeometryInstance3D.ShadowCastingSetting.Off);
                }
                else if (simpler == i)
                {
                    AddSquare(all, copies, from, details[i].UpTo, GeometryInstance3D.ShadowCastingSetting.On);
                }
                else
                {
                    AddSquare(all, copies, from, details[i].UpTo, GeometryInstance3D.ShadowCastingSetting.Off);
                    AddSquare(all, Copies(meshes[simpler], [.. square], places, colours), from, details[i].UpTo, GeometryInstance3D.ShadowCastingSetting.ShadowsOnly);
                }

                from = details[i].UpTo;
            }
        }
    }

    /// <summary>A model's part, drawn at any distance with its own materials.</summary>
    /// <param name="parent">The node the copies are added to.</param>
    /// <param name="name">What they are, for the scene tree.</param>
    /// <param name="mesh">The part.</param>
    /// <param name="places">Where each copy stands.</param>
    /// <param name="colours">Each copy's colour, or empty when the mesh has its own.</param>
    public static void Add(Node3D parent, string name, ArrayMesh mesh, List<Transform3D> places, List<Color> colours)
    {
        ArgumentNullException.ThrowIfNull(parent);
        ArgumentNullException.ThrowIfNull(places);
        ArgumentNullException.ThrowIfNull(colours);
        if (places.Count == 0)
        {
            return;
        }

        var all = new Node3D { Name = name };
        parent.AddChild(all);
        foreach (var square in Enumerable.Range(0, places.Count).GroupBy(i => SquareOf(places[i], Square)))
        {
            AddSquare(all, Copies(mesh, [.. square], places, colours), 0, 0, GeometryInstance3D.ShadowCastingSetting.On);
        }
    }

    private static (int X, int Z) SquareOf(Transform3D place, float side) => ((int)MathF.Floor(place.Origin.X / side), (int)MathF.Floor(place.Origin.Z / side));

    private static MultiMesh Copies(ArrayMesh mesh, int[] which, List<Transform3D> places, List<Color> colours)
    {
        var copies = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = colours.Count > 0,
            Mesh = mesh,
            InstanceCount = which.Length,
        };
        for (var i = 0; i < which.Length; i++)
        {
            copies.SetInstanceTransform(i, places[which[i]]);
            if (colours.Count > 0)
            {
                copies.SetInstanceColor(i, colours[which[i]]);
            }
        }

        return copies;
    }

    private static void AddSquare(Node3D parent, MultiMesh copies, float from, float upTo, GeometryInstance3D.ShadowCastingSetting shadow) =>
        parent.AddChild(new MultiMeshInstance3D { Multimesh = copies, VisibilityRangeBegin = from, VisibilityRangeEnd = upTo, CastShadow = shadow });

    /// <summary>One version of a mesh.</summary>
    /// <param name="Mesh">The mesh.</param>
    /// <param name="UpTo">The distance to the camera it is drawn up to, in metres; 0 for any distance.</param>
    internal sealed record Detail(MeshBuilder Mesh, float UpTo);
}
