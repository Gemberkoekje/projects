using Godot;

namespace GemberMarket.Presentation.World.Props;

/// <summary>The kit's cars are modelled in white paint, which takes the colour of each copy.</summary>
internal static class CarPaint
{
    // The paint material's name (tools/blender/cars.py).
    private const string Paint = "paint";

    /// <summary>A copy of a car's body that takes its paint from the copies' colours.</summary>
    public static ArrayMesh Painted(Mesh mesh)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        var own = (ArrayMesh)mesh.Duplicate();
        for (var s = 0; s < own.GetSurfaceCount(); s++)
        {
            if (own.SurfaceGetMaterial(s) is StandardMaterial3D { ResourceName: Paint } paint)
            {
                var coloured = (StandardMaterial3D)paint.Duplicate();
                coloured.VertexColorUseAsAlbedo = true;
                coloured.VertexColorIsSrgb = true;
                own.SurfaceSetMaterial(s, coloured);
            }
        }

        return own;
    }
}
