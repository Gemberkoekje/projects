using GemberMarket.Presentation.World.Rules;
using Godot;

namespace GemberMarket.Presentation.World.Props;

/// <summary>
/// The models in kit/models.json: each scene loaded once, then instanced at its scale, or taken apart into its
/// meshes by node name (the store front's modules).
/// </summary>
internal sealed class ModelLibrary
{
    private readonly Dictionary<string, ModelRules> models;
    private readonly Dictionary<string, PackedScene> scenes = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Vector3> sizes = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Dictionary<string, Mesh>> meshes = new(StringComparer.Ordinal);

    /// <summary>A library over the kit's model list.</summary>
    public ModelLibrary(ModelList list)
    {
        ArgumentNullException.ThrowIfNull(list);
        models = list.Models.ToDictionary(m => m.Id, StringComparer.Ordinal);
    }

    /// <summary>A new instance of a model, turned to face +Z and scaled to metres, not yet in the tree.</summary>
    /// <exception cref="InvalidDataException">The model or its scene is missing.</exception>
    public Node3D Instance(string id)
    {
        var model = Rules(id);
        var node = Scene(model).Instantiate<Node3D>();
        node.Name = id;
        node.Rotation = new Vector3(0, -Mathf.DegToRad((float)model.Turn), 0);
        node.Scale = new Vector3((float)model.Scale[0], (float)model.Scale[1], (float)model.Scale[2]);
        return node;
    }

    /// <summary>How large a model is in metres, facing +Z.</summary>
    /// <exception cref="InvalidDataException">The model or its scene is missing.</exception>
    public Vector3 Size(string id)
    {
        if (!sizes.TryGetValue(id, out var size))
        {
            var root = Instance(id);
            var (low, high) = (Vector3.Inf, -Vector3.Inf);
            foreach (var mesh in root.FindChildren("*", nameof(MeshInstance3D), true, false).OfType<MeshInstance3D>())
            {
                var place = mesh.Transform;
                for (var parent = mesh.GetParent() as Node3D; parent is not null; parent = parent.GetParent() as Node3D)
                {
                    place = parent.Transform * place;
                }

                var bounds = place * mesh.GetAabb();
                low = low.Min(bounds.Position);
                high = high.Max(bounds.End);
            }

            root.Free();
            sizes[id] = size = high - low;
        }

        return size;
    }

    /// <summary>A model's meshes by node name, unscaled: for kits of parts such as the store front.</summary>
    /// <exception cref="InvalidDataException">The model or its scene is missing.</exception>
    public IReadOnlyDictionary<string, Mesh> Meshes(string id)
    {
        if (!meshes.TryGetValue(id, out var found))
        {
            var root = Scene(Rules(id)).Instantiate<Node3D>();
            found = root.FindChildren("*", nameof(MeshInstance3D), true, false)
                .OfType<MeshInstance3D>()
                .ToDictionary(m => m.Name.ToString(), m => m.Mesh, StringComparer.Ordinal);
            root.Free();
            meshes[id] = found;
        }

        return found;
    }

    private ModelRules Rules(string id) =>
        models.TryGetValue(id, out var model)
            ? model
            : throw new InvalidDataException($"No model '{id}' in world/{KitLoader.ModelsFile}.");

    private PackedScene Scene(ModelRules model)
    {
        if (!scenes.TryGetValue(model.Id, out var scene))
        {
            if (!ResourceLoader.Exists(model.Scene))
            {
                throw new InvalidDataException($"Model '{model.Id}': no scene at {model.Scene} (run tools/blender/build.sh, then import).");
            }

            scene = GD.Load<PackedScene>(model.Scene);
            scenes[model.Id] = scene;
        }

        return scene;
    }
}
