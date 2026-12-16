using GemberMarket.Presentation.World.Rules;
using Godot;

namespace GemberMarket.Presentation.World.Traffic;

/// <summary>
/// The decorative road users' models, built in code (no generative AI, no downloaded assets): cars in five body
/// shapes from their sizes in kit/traffic.json, a cyclist on an upright Dutch bicycle, and a pedestrian. Cars and
/// bicycles are low-poly and flat-shaded like die-cast models; the people rounded like painted model figures (W3b).
/// The paint, clothes and lights come from each instance (materials/decor.gdshader).
/// Models face +Z with their origin on the ground under their middle.
/// </summary>
internal static class DecorModels
{
    // How many sides a figure's limbs have (W3b).
    private const int Sides = 6;

    private static readonly Color Tyre = Color.FromHtml("#1E2326");
    private static readonly Color Trim = Color.FromHtml("#2A2F33");
    private static readonly Color Hub = Color.FromHtml("#9AA0A4");
    private static readonly Color Glass = Color.FromHtml("#26333A");
    private static readonly Color Shoes = Color.FromHtml("#2A2522");
    private static readonly Color Saddle = Color.FromHtml("#2B2420");

    /// <summary>A car of the given shape and size.</summary>
    public static ArrayMesh Car(CarModelRules model)
    {
        ArgumentNullException.ThrowIfNull(model);
        var mesh = new DecorMeshBuilder();
        var length = (float)model.Length;
        var width = (float)model.Width;
        var height = (float)model.Height;
        var front = length / 2;
        var rear = -length / 2;
        var clearance = 0.2f;
        var van = model.Shape == CarShape.Van;
        var belt = van ? 1.0f : height * 0.6f;
        var wheel = van ? 0.33f : 0.31f;

        // The cabin's outline: rear base, rear top, front top, front base, from the shape.
        var (rearBase, rearTop, frontTop, frontBase) = model.Shape switch
        {
            CarShape.Sedan => (rear + 0.95f, rear + 1.45f, front - 1.9f, front - 1.2f),
            CarShape.Estate => (rear + 0.08f, rear + 0.22f, front - 1.95f, front - 1.25f),
            CarShape.CityCar => (rear + 0.08f, rear + 0.28f, front - 1.35f, front - 0.8f),
            CarShape.Van => (rear + 0.02f, rear + 0.04f, front - 1.45f, front - 0.95f),
            _ => (rear + 0.1f, rear + 0.34f, front - 1.7f, front - 1.05f),
        };

        // The lower body: a bonnet sloping down to the nose, chamfered at the bumpers.
        var bonnet = van ? belt - 0.12f : belt - 0.08f;
        var nose = van ? belt - 0.38f : belt - 0.24f;
        Vector2[] body =
        [
            new(rear + 0.06f, clearance), new(front - 0.08f, clearance), new(front, clearance + 0.1f), new(front, nose),
            new(front - 0.3f, bonnet), new(frontBase, belt), new(rearBase, belt), new(rear, belt - 0.06f), new(rear, clearance + 0.1f),
        ];
        mesh.Profile(body, -width / 2, width / 2, Colors.White, DecorRole.Paint, _ => (Colors.White, DecorRole.Paint));

        // The cabin: glass all round under a painted roof; a van's load box is painted, with windows only in the cab.
        var cabinHalf = (width / 2) - 0.07f;
        Vector2[] cabin = [new(rearBase, belt), new(frontBase, belt), new(frontTop, height), new(rearTop, height)];
        mesh.Profile(cabin, -cabinHalf, cabinHalf, Colors.White, van ? DecorRole.Paint : DecorRole.Glass, edge => edge switch
        {
            2 => (Colors.White, DecorRole.Paint),
            3 when van => (Colors.White, DecorRole.Paint),
            _ => (Glass, DecorRole.Glass),
        });
        if (van)
        {
            foreach (var side in new[] { -1f, 1f })
            {
                var x = side * (cabinHalf + 0.005f);
                var z0 = frontTop - 0.55f;
                var z1 = frontTop + 0.05f;
                mesh.Quad(new Vector3(x, belt + 0.12f, z0), new Vector3(x, belt + 0.12f, z1), new Vector3(x, height - 0.18f, z1), new Vector3(x, height - 0.18f, z0), Vector3.Right * side, Glass, DecorRole.Glass);
            }
        }

        // Bumpers, lights and wheels.
        mesh.Box(new Vector3(-width / 2 - 0.01f, clearance, front - 0.06f), new Vector3(width / 2 + 0.01f, clearance + 0.16f, front + 0.03f), Trim, DecorRole.None);
        mesh.Box(new Vector3(-width / 2 - 0.01f, clearance, rear - 0.03f), new Vector3(width / 2 + 0.01f, clearance + 0.16f, rear + 0.06f), Trim, DecorRole.None);
        var tailTop = model.Shape == CarShape.Sedan ? belt - 0.04f : belt - 0.1f;
        foreach (var side in new[] { -1f, 1f })
        {
            var outer = side * ((width / 2) - 0.04f);
            var inner = side * ((width / 2) - 0.3f);
            mesh.Box(new Vector3(Math.Min(outer, inner), tailTop - 0.16f, rear - 0.02f), new Vector3(Math.Max(outer, inner), tailTop, rear + 0.02f), Colors.White, DecorRole.TailLight);
            mesh.Box(new Vector3(Math.Min(outer, inner), nose - 0.14f, front - 0.02f), new Vector3(Math.Max(outer, inner), nose - 0.02f, front + 0.015f), Colors.White, DecorRole.HeadLight);
            var x = side * ((width / 2) - 0.08f);
            foreach (var axle in new[] { front - (van ? 0.75f : 0.82f), rear + (van ? 0.85f : 0.78f) })
            {
                mesh.Wheel(new Vector3(x, wheel, axle), wheel, 0.2f, 10, Tyre, DecorRole.None);
                mesh.Wheel(new Vector3(x + (side * 0.1f), wheel, axle), wheel * 0.55f, 0.02f, 8, Hub, DecorRole.None);
            }
        }

        return mesh.Commit();
    }

    /// <summary>A cyclist sitting upright on a Dutch bicycle, pedalling (legs swing about the saddle).</summary>
    public static ArrayMesh Bicycle()
    {
        var mesh = new DecorMeshBuilder();
        const float Wheel = 0.34f;
        const float Axle = 0.54f;
        foreach (var z in new[] { -Axle, Axle })
        {
            mesh.Wheel(new Vector3(0, Wheel, z), Wheel, 0.05f, 12, Tyre, DecorRole.None);
            mesh.Wheel(new Vector3(0, Wheel, z), 0.06f, 0.07f, 6, Hub, DecorRole.None);
        }

        // Frame: a step-through with mudguards and a rack.
        var seat = new Vector3(0, 0.92f, -0.2f);
        var head = new Vector3(0, 0.88f, 0.4f);
        var crank = new Vector3(0, 0.3f, 0.0f);
        mesh.Beam(new Vector3(0, Wheel, -Axle), crank, 0.02f, 0.02f, Colors.White, DecorRole.Frame);
        mesh.Beam(crank, seat, 0.025f, 0.025f, Colors.White, DecorRole.Frame);
        mesh.Beam(crank, head, 0.03f, 0.03f, Colors.White, DecorRole.Frame);
        mesh.Beam(new Vector3(0, Wheel, Axle), head, 0.02f, 0.02f, Colors.White, DecorRole.Frame);
        mesh.Beam(new Vector3(0, Wheel, -Axle), seat + new Vector3(0, -0.04f, 0), 0.015f, 0.015f, Colors.White, DecorRole.Frame);
        mesh.Box(new Vector3(-0.09f, 0.78f, -0.62f), new Vector3(0.09f, 0.81f, -0.22f), Trim, DecorRole.None);
        mesh.Box(new Vector3(-0.07f, 0.95f, -0.3f), new Vector3(0.07f, 1.0f, -0.12f), Saddle, DecorRole.None);
        mesh.Beam(head, head + new Vector3(0, 0.16f, -0.08f), 0.02f, 0.02f, Trim, DecorRole.None);
        mesh.Box(new Vector3(-0.3f, 1.02f, 0.3f), new Vector3(0.3f, 1.05f, 0.34f), Trim, DecorRole.None);

        // The rider: legs to the pedals, a straight back, arms to the bars; rounded like the people on foot (W3b).
        foreach (var side in new[] { -1f, 1f })
        {
            var limb = side > 0 ? DecorLimb.LeftPedal : DecorLimb.RightPedal;
            var hipAt = new Vector3(side * 0.1f, 0.98f, -0.2f);
            var knee = new Vector3(side * 0.11f, 0.68f, 0.12f);
            var foot = new Vector3(side * 0.12f, 0.26f, 0.05f);
            mesh.Tube(hipAt + new Vector3(0, 0, -0.04f), knee, new Vector2(0.08f, 0.08f), new Vector2(0.06f, 0.06f), Sides, Colors.White, DecorRole.Trousers, limb);
            mesh.Tube(knee + new Vector3(0, 0.04f, 0.02f), foot, new Vector2(0.06f, 0.06f), new Vector2(0.05f, 0.05f), Sides, Colors.White, DecorRole.Trousers, limb);
            mesh.Ball(foot + new Vector3(0, -0.01f, 0.03f), new Vector3(0.055f, 0.045f, 0.11f), 6, 4, Shoes, DecorRole.None, limb);
            var shoulderAt = new Vector3(side * 0.2f, 1.45f, -0.1f);
            var hand = new Vector3(side * 0.26f, 1.06f, 0.3f);
            mesh.Tube(shoulderAt, hand, new Vector2(0.052f, 0.052f), new Vector2(0.042f, 0.042f), Sides, Colors.White, DecorRole.Shirt);
            mesh.Ball(hand, new Vector3(0.04f, 0.045f, 0.05f), 6, 4, Colors.White, DecorRole.Skin);
        }

        mesh.Tube(new Vector3(0, 0.9f, -0.23f), new Vector3(0, 1.52f, -0.12f), new Vector2(0.18f, 0.115f), new Vector2(0.215f, 0.125f), Sides + 2, Colors.White, DecorRole.Shirt);
        Head(mesh, new Vector3(0, 1.64f, -0.1f));
        return mesh.Commit();
    }

    /// <summary>
    /// A person walking: legs and arms swing about the hips and shoulders. Since W3b rounded like a painted model
    /// figure rather than built from boxes.
    /// </summary>
    public static ArrayMesh Person()
    {
        var mesh = new DecorMeshBuilder();
        foreach (var side in new[] { -1f, 1f })
        {
            var leg = side > 0 ? DecorLimb.LeftLeg : DecorLimb.RightLeg;
            var arm = side > 0 ? DecorLimb.LeftArm : DecorLimb.RightArm;
            var x = side * 0.095f;
            mesh.Tube(new Vector3(x, 0.94f, 0), new Vector3(x, 0.05f, -0.01f), new Vector2(0.08f, 0.085f), new Vector2(0.05f, 0.055f), Sides, Colors.White, DecorRole.Trousers, leg);
            mesh.Ball(new Vector3(x, 0.045f, 0.035f), new Vector3(0.055f, 0.045f, 0.11f), 6, 4, Shoes, DecorRole.None, leg);
            var a = side * 0.25f;
            mesh.Tube(new Vector3(a, 1.44f, 0), new Vector3(side * 0.265f, 0.84f, 0.01f), new Vector2(0.055f, 0.055f), new Vector2(0.042f, 0.042f), Sides, Colors.White, DecorRole.Shirt, arm);
            mesh.Ball(new Vector3(side * 0.265f, 0.79f, 0.01f), new Vector3(0.038f, 0.055f, 0.045f), 6, 4, Colors.White, DecorRole.Skin, arm);
        }

        mesh.Tube(new Vector3(0, 0.84f, 0), new Vector3(0, 1.5f, 0), new Vector2(0.18f, 0.115f), new Vector2(0.215f, 0.125f), Sides + 2, Colors.White, DecorRole.Shirt);
        Head(mesh, new Vector3(0, 1.62f, 0.005f));
        return mesh.Commit();
    }

    // A painted figure's neck, head and hair, the head's middle at centre.
    private static void Head(DecorMeshBuilder mesh, Vector3 centre)
    {
        mesh.Tube(centre + new Vector3(0, -0.2f, -0.01f), centre + new Vector3(0, -0.06f, -0.01f), new Vector2(0.05f, 0.05f), new Vector2(0.048f, 0.048f), Sides, Colors.White, DecorRole.Skin);
        mesh.Ball(centre, new Vector3(0.09f, 0.115f, 0.1f), 8, 6, Colors.White, DecorRole.Skin);
        mesh.Ball(centre + new Vector3(0, 0.05f, -0.025f), new Vector3(0.097f, 0.095f, 0.105f), 8, 6, Colors.White, DecorRole.Hair);
    }
}
