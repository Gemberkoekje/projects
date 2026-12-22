using GemberMarket.Presentation.World.Geometry;
using Godot;

namespace GemberMarket.Presentation.World.Streets;

/// <summary>
/// The repeated street props, each built once and drawn many times through a MultiMesh: a lamp post and a bollard.
/// </summary>
internal static class PropMeshes
{
    /// <summary>An old-town street lamp: a dark post on a plinth with a lantern on top, about 4 m tall.</summary>
    public static MeshBuilder Lamp(Color post)
    {
        var mesh = new MeshBuilder();
        var light = new Color(0.98f, 0.9f, 0.68f);
        mesh.Box(new Vector3(0, 0.3f, 0), new Vector3(0.14f, 0, 0), new Vector3(0, 0.3f, 0), new Vector3(0, 0, 0.14f), post, 0.03f);
        mesh.Box(new Vector3(0, 1.95f, 0), new Vector3(0.055f, 0, 0), new Vector3(0, 1.4f, 0), new Vector3(0, 0, 0.055f), post, 0.015f);
        mesh.Box(new Vector3(0, 3.38f, 0), new Vector3(0.13f, 0, 0), new Vector3(0, 0.04f, 0), new Vector3(0, 0, 0.13f), post, 0.01f);
        mesh.Prism(Ring(4, 0.2f, Mathf.Pi / 4), 3.42f, 3.86f, 0, light, light);
        Shapes.Pyramid(mesh, new Vector3(0, 3.86f, 0), Vector3.Right, Vector3.Back, 0.25f, 0.3f, post);
        mesh.Box(new Vector3(0, 4.2f, 0), new Vector3(0.03f, 0, 0), new Vector3(0, 0.05f, 0), new Vector3(0, 0, 0.03f), post);
        return mesh;
    }

    /// <summary>A cast-iron bollard about 0.9 m tall, with a knob on top.</summary>
    public static MeshBuilder Bollard(Color colour)
    {
        var mesh = new MeshBuilder();
        mesh.Prism(Ring(8, 0.095f, Mathf.Pi / 8), 0, 0.78f, 0.02f, colour, colour);
        mesh.Prism(Ring(8, 0.07f, Mathf.Pi / 8), 0.78f, 0.9f, 0.03f, colour, colour);
        return mesh;
    }

    private static Vector2[] Ring(int sides, float radius, float turn) =>
        Enumerable.Range(0, sides).Select(i => Vector2.FromAngle(turn + (i * Mathf.Tau / sides)) * radius).ToArray();
}
