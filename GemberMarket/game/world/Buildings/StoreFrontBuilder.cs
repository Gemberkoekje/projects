using GemberMarket.Presentation.World.Props;
using GemberMarket.Presentation.World.Rules;
using Godot;

namespace GemberMarket.Presentation.World.Buildings;

/// <summary>
/// Lines up the GemberMarket store front's modules (tools/blender/store_front.py) along a store's ground floor,
/// whatever its width: an end pilaster at each end, display bays stretched a little to fill the front, and the
/// door bay near the middle; then the mark and the name on the fascia over the door and a hanging sign at one
/// end. The modules are merged into one mesh per store, a surface per material.
/// </summary>
internal static class StoreFrontBuilder
{
    /// <summary>The store front's id in kit/models.json.</summary>
    public const string ModelId = "store-front";

    // The modules' sizes, as store_front.py builds them.
    internal const float ModuleHeight = 4.6f;
    private const float PilasterOut = 0.2f;
    private const float FasciaOut = 0.3f;
    private const float FasciaBottom = 3.5f;
    private const float FasciaTop = 4.4f;
    private const float LogoSize = 0.72f;

    // The lettering: its em in metres (capitals are about 0.7 of it) and the texture's metres per pixel.
    private const float LetterEm = 0.66f;
    private const float LetterPixel = 0.004f;
    private const float LetterGap = 0.28f;

    // The hanging sign's bracket starts this high on the wall, so the sign clears 2.5 m.
    private const float BladeHeight = 2.55f;

    // The sliding doors' places in the door bay (store_front.py: the opening runs from 0.52 to 2.88 m).
    private const float LeftLeaf = 0.51f;
    private const float RightLeaf = 1.69f;

    /// <summary>Adds a store's front under <paramref name="parent"/>, with its sliding doors shut.</summary>
    /// <returns>The entrance, to open its doors.</returns>
    /// <exception cref="InvalidDataException">The store-front model lacks a module, or the brand's font is missing.</exception>
    public static StoreEntrance Build(Node3D parent, StoreFrontPlan plan, ModelLibrary models, BrandRules brand)
    {
        ArgumentNullException.ThrowIfNull(parent);
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(models);
        ArgumentNullException.ThrowIfNull(brand);
        var meshes = models.Meshes(ModelId);
        var frame = plan.Frame;
        var rise = plan.Height / ModuleHeight;
        var surfaces = new SortedDictionary<string, (Material Material, SurfaceTool Tool)>(StringComparer.Ordinal);

        void Add(string module, float u, float v, float n, float stretch, float lift)
        {
            if (!meshes.TryGetValue(module, out var mesh))
            {
                throw new InvalidDataException($"Model '{ModelId}' has no module '{module}' (run tools/blender/build.sh, then import).");
            }

            var place = new Transform3D(new Basis(frame.U * stretch, Vector3.Up * lift, frame.N), frame.At(u, v, n));
            for (var s = 0; s < mesh.GetSurfaceCount(); s++)
            {
                var material = mesh.SurfaceGetMaterial(s);
                var key = material.ResourceName;
                if (!surfaces.TryGetValue(key, out var surface))
                {
                    surface = (material, new SurfaceTool());
                    surface.Tool.Begin(Mesh.PrimitiveType.Triangles);
                    surfaces[key] = surface;
                }

                surface.Tool.AppendFrom(mesh, s, place);
            }
        }

        // Pilasters at the ends; between them the door bay with display bays either side (StoreFrontPlan).
        Add("Pilaster", 0, 0, 0, 1, rise);
        for (var i = 0; i < plan.Bays; i++)
        {
            Add(i % 2 == 0 ? "Bay" : "BayB", plan.BayAt(i), 0, 0, plan.BayWidth / StoreFrontPlan.UsualBay, rise);
        }

        var stretch = plan.DoorWidth / StoreFrontPlan.UsualDoor;
        Add("DoorBay", plan.DoorLeft, 0, 0, stretch, rise);
        Add("Pilaster", plan.Width - StoreFrontPlan.Pilaster, 0, 0, 1, rise);

        // The mark and the name, centred together over the door.
        if (!ResourceLoader.Exists(brand.Font))
        {
            throw new InvalidDataException($"The brand's font {brand.Font} is missing (world/{KitLoader.BuildingsFile}).");
        }

        var font = GD.Load<Font>(brand.Font);
        var fontSize = (int)Math.Round(LetterEm / LetterPixel);
        var textWidth = font.GetStringSize(brand.Name, HorizontalAlignment.Left, -1, fontSize).X * LetterPixel;
        var groupWidth = LogoSize + LetterGap + textWidth;
        var start = Math.Clamp(plan.DoorMiddle - (groupWidth / 2), StoreFrontPlan.Pilaster, Math.Max(StoreFrontPlan.Pilaster, plan.Width - StoreFrontPlan.Pilaster - groupWidth));
        var fascia = (FasciaBottom + FasciaTop) / 2 * rise;
        Add("Logo", start + (LogoSize / 2), fascia, FasciaOut, 1, 1);
        var blade = plan.Mirrored ? plan.Width - (StoreFrontPlan.Pilaster / 2) : StoreFrontPlan.Pilaster / 2;
        Add("BladeSign", blade, BladeHeight, PilasterOut, 1, 1);

        var merged = new ArrayMesh();
        foreach (var (material, tool) in surfaces.Values)
        {
            tool.SetMaterial(material);
            tool.Commit(merged);
        }

        parent.AddChild(new MeshInstance3D { Name = $"Store front {plan.LotId}", Mesh = merged });
        var centre = frame.At(start + LogoSize + LetterGap + (textWidth / 2), fascia, FasciaOut + 0.01f);
        parent.AddChild(new Label3D
        {
            Name = $"Sign {plan.LotId}",
            Text = brand.Name,
            Font = font,
            FontSize = fontSize,
            PixelSize = LetterPixel,
            Modulate = Palette.Parse(brand.Sign),
            OutlineSize = 0,
            DoubleSided = false,
            AlphaCut = Label3D.AlphaCutMode.OpaquePrepass,
            Transform = new Transform3D(Basis.LookingAt(-frame.N, Vector3.Up), centre),
        });

        if (!meshes.TryGetValue("DoorLeaf", out var leaf))
        {
            throw new InvalidDataException($"Model '{ModelId}' has no module 'DoorLeaf' (run tools/blender/build.sh, then import).");
        }

        var leaves = new[] { LeftLeaf, RightLeaf }.Select((at, i) => new MeshInstance3D
        {
            Name = $"Store door {i + 1} {plan.LotId}",
            Mesh = leaf,
            Transform = new Transform3D(new Basis(frame.U * stretch, Vector3.Up * rise, frame.N), frame.At(plan.DoorLeft + (at * stretch), 0, 0)),
        }).ToArray();
        foreach (var node in leaves)
        {
            parent.AddChild(node);
        }

        return new StoreEntrance(frame.At(plan.DoorMiddle, 0, 0), frame.U, frame.N, leaves[0], leaves[1]);
    }
}
