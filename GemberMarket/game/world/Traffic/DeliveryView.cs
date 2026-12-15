using GemberMarket.Presentation.World.Buildings;
using GemberMarket.Presentation.World.Props;
using GemberMarket.Presentation.World.Rules;
using Godot;

namespace GemberMarket.Presentation.World.Traffic;

/// <summary>
/// A van's delivery at a store (W3): while the feed has its rear doors open, the driver takes the roll cages out
/// one at a time, from the back of the hold forwards, wheels each to the store's door and inside, and brings it
/// back empty. The cages wait in the hold until their turn and go back in empty (Q45). Everything here is a
/// function of the time, so a screenshot at any moment shows the same thing.
/// </summary>
internal sealed class DeliveryView
{
    // Floor of the e-van's hold above the ground, and where the cages stand in it (the model's space: +Z forward,
    // +X the driver's left), rearmost first: they come out in this order.
    private const float HoldFloor = 0.55f;
    private static readonly Vector3[] Slots =
    [
        new(0, HoldFloor, -1.72f),
        new(0.41f, HoldFloor, -0.88f),
        new(-0.41f, HoldFloor, -0.88f),
        new(0.41f, HoldFloor, -0.04f),
        new(-0.41f, HoldFloor, -0.04f),
    ];

    private readonly VanView van;
    private readonly DeliveryRules rules;
    private readonly IReadOnlyList<StoreDoor> doors;
    private readonly Node3D[] held;
    private readonly Node3D moving;
    private readonly float stride;
    private readonly List<(Vector2 Position, Vector2 Facing, float Phase, (int, int, int, int) Clothes)> crew = [];

    /// <summary>Makes the cages for a van: in its hold, and one to wheel about.</summary>
    public DeliveryView(Node3D parent, VanView van, ModelLibrary models, DeliveryRules rules, IReadOnlyList<StoreDoor> doors, float stride)
    {
        ArgumentNullException.ThrowIfNull(parent);
        ArgumentNullException.ThrowIfNull(van);
        ArgumentNullException.ThrowIfNull(models);
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(doors);
        this.van = van;
        this.rules = rules;
        this.doors = doors;
        this.stride = stride;
        held = new Node3D[rules.Cages.Count];
        for (var i = 0; i < held.Length; i++)
        {
            var cage = models.Instance("roll-cage");
            cage.Position = Slots[i];
            cage.Visible = false;
            held[i] = cage;
            van.Holder.AddChild(cage);
        }

        moving = models.Instance("roll-cage");
        moving.Visible = false;
        parent.AddChild(moving);
    }

    /// <summary>The driver, when on foot: where, which way, stride phase and clothes (the livery).</summary>
    public IReadOnlyList<(Vector2 Position, Vector2 Facing, float Phase, (int Shirt, int Trousers, int Skin, int Hair) Clothes)> Crew => crew;

    /// <summary>Shows the delivery at a time of the feed's script; call after the van is placed.</summary>
    public void Show(double time)
    {
        crew.Clear();
        moving.Visible = false;
        foreach (var cage in held)
        {
            cage.Visible = false;
        }

        if (!van.Holder.Visible)
        {
            return;
        }

        foreach (var (start, end) in van.DoorWindows())
        {
            if (time >= start && time <= end)
            {
                Unload(time, start, end);
                return;
            }
        }
    }

    private void Unload(double time, double start, double end)
    {
        var (position, facing) = van.Pose;
        var right = new Vector2(-facing.Y, facing.X);
        var rear = position - (facing * (van.Length / 2));
        var behind = rear - (facing * 1.1f);
        var door = doors.Count == 0 ? null : doors.MinBy(d => d.Position.DistanceSquaredTo(position));
        var outward = door is null ? Vector2.Zero : door.Position - behind;
        var side = outward.Dot(right) >= 0 ? 1 : -1;
        var aside = behind + (right * side * 1.3f) + (facing * 0.6f);
        var standing = (aside, (behind - aside).Normalized(), 0f, Clothes);

        // Before the first cage and after the last, the driver stands by the doors; once the last is back, every
        // cage in the hold is empty. With no store door near, nothing is unloaded.
        var opened = start + rules.DoorSeconds + 1;
        var closing = end - rules.DoorSeconds - 2;
        var unloads = door is not null && door.Position.DistanceTo(position) <= 40;
        for (var i = 0; i < held.Length; i++)
        {
            held[i].Visible = true;
            RollCageRig.SetLoad(held[i], unloads && time > closing ? CargoLoad.Empty : rules.Cages[i]);
        }

        if (door is null || !unloads || time < opened || time > closing)
        {
            if (time > start + 1 && time < end - 1)
            {
                crew.Add(standing);
            }

            return;
        }

        // The walk: from behind the van to the pavement in front of the door, through it and a little inside.
        var path = new[] { behind, door.Position + (door.Out * 1.4f), door.Position, door.Position - (door.Out * 2.5f) };
        var lengths = new float[path.Length];
        for (var p = 1; p < path.Length; p++)
        {
            lengths[p] = lengths[p - 1] + path[p - 1].DistanceTo(path[p]);
        }

        var total = lengths[^1];
        var atDoor = lengths[2];
        var load = (float)rules.Load;
        var walk = total / (float)rules.Walk;
        var count = held.Length;
        var window = (float)(closing - opened);
        var inside = Math.Max((float)rules.Inside, (window / count) - (2 * load) - (2 * walk));
        var cycle = (2 * load) + (2 * walk) + inside;

        // Where the door is far, every step quickens so the last cage is back before the doors close.
        var quicken = Math.Min(1, window / (count * cycle));
        load *= quicken;
        walk *= quicken;
        inside *= quicken;
        cycle *= quicken;
        var speed = total / walk;
        var k = (int)Math.Floor((time - opened) / cycle);
        if (k >= count)
        {
            for (var i = 0; i < count; i++)
            {
                RollCageRig.SetLoad(held[i], CargoLoad.Empty);
            }

            crew.Add(standing);
            return;
        }

        for (var i = 0; i < count; i++)
        {
            if (i < k)
            {
                RollCageRig.SetLoad(held[i], CargoLoad.Empty);
            }
        }

        held[k].Visible = false;
        var u = (float)(time - opened - (k * cycle));
        var slot = van.Holder.Transform * Slots[k];
        var outPoint = Along(path, lengths, 1.0f);
        var loaded = rules.Cages[k];
        if (u < load)
        {
            // Out of the hold and down on the tail lift.
            ShowCage(slot.Lerp(new Vector3(outPoint.X, 0, outPoint.Y), u / load), facing, loaded);
            crew.Add(standing);
        }
        else if (u < load + walk)
        {
            var s = 1 + ((u - load) * speed);
            Walk(path, lengths, s, s - 1, atDoor, loaded, true);
        }
        else if (u < load + walk + inside)
        {
            // Inside the store.
        }
        else if (u < load + (2 * walk) + inside)
        {
            var s = total - 1 - ((u - load - walk - inside) * speed);
            Walk(path, lengths, Math.Max(1, s), Math.Max(1, s) + 1, atDoor, CargoLoad.Empty, false);
        }
        else
        {
            var t = (u - load - (2 * walk) - inside) / load;
            ShowCage(new Vector3(outPoint.X, 0, outPoint.Y).Lerp(slot, Math.Clamp(t, 0, 1)), facing, CargoLoad.Empty);
            crew.Add(standing);
        }
    }

    // The driver pushes the cage in front: towards the store with it full, back to the van with it empty.
    private void Walk(Vector2[] path, float[] lengths, float cageAt, float crewAt, float atDoor, CargoLoad load, bool going)
    {
        var cage = Along(path, lengths, cageAt);
        var person = Along(path, lengths, crewAt);
        var heading = (cage - person).LengthSquared() > 1e-4f ? (cage - person).Normalized() : Vector2.Up;
        if (cageAt < atDoor + 0.3f)
        {
            ShowCage(new Vector3(cage.X, 0, cage.Y), going ? heading : -heading, load);
        }

        if (crewAt < atDoor + 0.3f)
        {
            crew.Add((person, heading, crewAt / stride * MathF.PI, Clothes));
        }
    }

    private void ShowCage(Vector3 at, Vector2 facing, CargoLoad load)
    {
        moving.Visible = true;
        var forward = new Vector3(facing.X, 0, facing.Y);
        moving.Transform = new Transform3D(Basis.LookingAt(forward, Vector3.Up, true), at + new Vector3(0, 0.035f, 0));
        RollCageRig.SetLoad(moving, load);
    }

    private static (int, int, int, int) Clothes => (DecorPalette.Crew, DecorPalette.Crew, 0, 0);

    private static Vector2 Along(Vector2[] path, float[] lengths, float s)
    {
        s = Math.Clamp(s, 0, lengths[^1]);
        for (var p = 1; p < path.Length; p++)
        {
            if (s <= lengths[p])
            {
                var piece = lengths[p] - lengths[p - 1];
                return piece < 1e-4f ? path[p] : path[p - 1].Lerp(path[p], (s - lengths[p - 1]) / piece);
            }
        }

        return path[^1];
    }
}
