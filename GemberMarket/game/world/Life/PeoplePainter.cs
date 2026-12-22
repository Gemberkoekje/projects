using GemberMarket.Presentation.World.Geometry;
using GemberMarket.Presentation.World.Streets;
using Godot;

namespace GemberMarket.Presentation.World.Life;

/// <summary>
/// Draws people who walk and cycle: painted figures like the ones that stand about the town, with knees. Everybody is
/// put together from the same few parts, so a part is one draw call however many people there are. Further away a
/// figure is one stiff piece.
/// </summary>
internal sealed class PeoplePainter
{
    private const float Hip = 0.86f;
    private const float Thigh = 0.42f;
    private const float Shin = 0.42f;
    private const float Ankle = 0.075f;
    private const float Shoulder = 1.38f;
    private const float Arm = 0.52f;

    // Two steps, and the share of them a foot stands on the ground.
    private const float Stride = 1.3f;
    private const float Standing = 0.56f;

    // The bicycle: its bottom bracket, crank and saddle, the hands on the bars, and the metres per turn of the pedals.
    private const float WheelRadius = 0.35f;
    private const float HalfWheelBase = 0.55f;
    private const float Crank = 0.165f;
    private const float Gear = 5.0f;
    private const float RiderLean = 0.2f;
    private const float Gravity = 9.8f;
    private static readonly Vector3 Bracket = new(0, 0.30f, -0.06f);
    private static readonly Vector3 Saddle = new(0, 0.97f, -0.27f);
    private static readonly Vector3 Grip = new(0.26f, 1.05f, 0.20f);
    private static readonly Color Shoes = new(0.13f, 0.12f, 0.12f);
    private static readonly Color Rubber = new(0.10f, 0.10f, 0.11f);
    private static readonly Color Steel = new(0.55f, 0.57f, 0.58f);

    private readonly Crowd trunks;
    private readonly Crowd heads;
    private readonly Crowd hair;
    private readonly Crowd limbs;
    private readonly Crowd blocks;
    private readonly Crowd frames;
    private readonly Crowd fittings;
    private readonly Crowd wheels;
    private readonly Crowd farCoats;
    private readonly Crowd farBodies;
    private readonly List<Crowd> all;

    /// <summary>A painter that draws under <paramref name="parent"/>.</summary>
    public PeoplePainter(Node3D parent)
    {
        ArgumentNullException.ThrowIfNull(parent);
        var paint = new StandardMaterial3D { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 0.75f, MetallicSpecular = 0.3f };

        // Wheels are seen from both sides.
        var thin = (StandardMaterial3D)paint.Duplicate();
        thin.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        Crowd Draw(string name, MeshBuilder mesh, Material material, bool shadows)
        {
            var made = new ArrayMesh();
            mesh.CommitTo(made, material);
            return new Crowd(parent, name, made, shadows);
        }

        trunks = Draw("Coats", Trunk(), paint, true);
        heads = Draw("Heads", Head(), paint, true);
        hair = Draw("Hair", Hair(), paint, false);
        limbs = Draw("Limbs", Limb(), paint, true);
        blocks = Draw("Hands and shoes", Block(), paint, false);
        frames = Draw("Bicycles", Frame(), paint, true);
        fittings = Draw("Bicycles' fittings", Fittings(), paint, false);
        wheels = Draw("Bicycles' wheels", Wheel(), thin, true);
        farCoats = Draw("Far coats", DressingMeshes.FigureCoat(true), paint, true);
        farBodies = Draw("Far figures", DressingMeshes.FigureBody(true), paint, true);
        all = [trunks, heads, hair, limbs, blocks, frames, fittings, wheels, farCoats, farBodies];
    }

    /// <summary>Starts a new frame.</summary>
    public void Clear() => all.ForEach(c => c.Clear());

    /// <summary>Shows everybody added since <see cref="Clear"/>.</summary>
    public void Show() => all.ForEach(c => c.Show(2));

    /// <summary>Adds somebody who is too far away to see the legs move.</summary>
    /// <param name="who">How they look.</param>
    /// <param name="at">Where they stand.</param>
    /// <param name="forward">The way they face.</param>
    public void AddFar(Person who, Vector3 at, Vector3 forward)
    {
        ArgumentNullException.ThrowIfNull(who);
        var place = new Transform3D(Basis.LookingAt(forward, Vector3.Up, true).Scaled(Vector3.One * who.Size), at);
        farCoats.Add(place, who.Coat);
        farBodies.Add(place, Colors.White);
    }

    /// <summary>Adds somebody on foot.</summary>
    /// <param name="who">How they look.</param>
    /// <param name="at">Where they are, on the ground.</param>
    /// <param name="forward">The way they face.</param>
    /// <param name="walked">How far they have walked, in metres: a foot on the ground stays where it is.</param>
    /// <param name="pace">How much of a stride: 0 standing, 1 a full walk.</param>
    public void AddWalker(Person who, Vector3 at, Vector3 forward, double walked, float pace)
    {
        ArgumentNullException.ThrowIfNull(who);
        var body = new Transform3D(Basis.LookingAt(forward, Vector3.Up, true).Scaled(Vector3.One * who.Size), at);
        var phase = (float)(walked / (Stride * who.Size) % 1);
        var reach = Stride * Standing / 2 * pace;

        // The hips are highest when one leg passes the other.
        var hips = Hip - (0.022f * pace * (1 + MathF.Cos(phase * 2 * Mathf.Tau)));
        var up = body.TranslatedLocal(new Vector3(0, hips - Hip, 0));
        Upper(who, up * new Transform3D(new Basis(Vector3.Right, 0.05f * pace), Vector3.Zero));
        foreach (var side in new[] { 1f, -1f })
        {
            var step = (phase + (side > 0 ? 0 : 0.5f)) % 1;
            Vector3 ankle;
            if (step < Standing)
            {
                ankle = new Vector3(0.085f * side, Ankle, reach * (1 - (2 * step / Standing)));
            }
            else
            {
                var u = (step - Standing) / (1 - Standing);
                var ease = u * u * (3 - (2 * u));
                ankle = new Vector3(0.085f * side, Ankle + (0.12f * pace * MathF.Sin(u * Mathf.Pi)), reach * ((2 * ease) - 1));
            }

            Leg(who, body, new Vector3(0.09f * side, hips, 0), ankle);
            var swing = -0.5f * pace * MathF.Cos((step - (Standing / 2) + 0.25f) * Mathf.Tau);
            var shoulder = new Vector3(0.235f * side, Shoulder + hips - Hip, 0.01f);
            Reach(who, body, shoulder, shoulder + new Vector3(0.045f * side, -Arm * MathF.Cos(swing), (Arm * MathF.Sin(swing)) + 0.03f));
        }
    }

    /// <summary>Adds somebody on a bicycle.</summary>
    /// <param name="who">How they look.</param>
    /// <param name="at">Where the bicycle's middle is, on the ground.</param>
    /// <param name="forward">The way it goes.</param>
    /// <param name="ridden">How far it has come, in metres.</param>
    /// <param name="speed">In m/s: whoever stands still puts a foot down.</param>
    /// <param name="bend">How sharply its way bends, in radians per metre, positive to the right.</param>
    /// <param name="signal">Which arm is out: -1 the left one, 1 the right one, 0 neither.</param>
    public void AddCyclist(Person who, Vector3 at, Vector3 forward, double ridden, float speed, float bend, int signal)
    {
        ArgumentNullException.ThrowIfNull(who);
        var lean = Math.Clamp(MathF.Atan(speed * speed * bend / Gravity), -0.35f, 0.35f);
        var bicycle = new Transform3D(Basis.LookingAt(forward, Vector3.Up, true) * new Basis(Vector3.Back, lean), at);
        frames.Add(bicycle, who.Bicycle);
        fittings.Add(bicycle, Colors.White);
        var roll = new Basis(Vector3.Right, (float)(ridden / WheelRadius % Mathf.Tau));
        wheels.Add(bicycle * new Transform3D(roll, new Vector3(0, WheelRadius, HalfWheelBase)), Colors.White);
        wheels.Add(bicycle * new Transform3D(roll, new Vector3(0, WheelRadius, -HalfWheelBase)), Colors.White);

        // Seated: the hips on the saddle, the back a little forward.
        var seated = bicycle * new Transform3D(new Basis(Vector3.Right, RiderLean), Saddle) * new Transform3D(Basis.Identity, new Vector3(0, -Hip, 0));
        Upper(who, seated);
        var stopped = 1 - Math.Clamp(speed / 0.9f, 0, 1);
        var turn = (float)(ridden / Gear % 1 * Mathf.Tau);
        foreach (var side in new[] { 1f, -1f })
        {
            var angle = turn + (side > 0 ? 0 : Mathf.Pi);
            var pedal = Bracket + new Vector3(0.11f * side, Crank * MathF.Cos(angle), Crank * MathF.Sin(angle));
            var ankle = pedal + new Vector3(0, Ankle, -0.05f);
            if (side > 0)
            {
                ankle = ankle.Lerp(new Vector3(0.30f, Ankle, 0.02f), stopped);
            }

            Leg(who, bicycle, Saddle + new Vector3(0.09f * side, 0, 0), ankle);
            var shoulder = bicycle.AffineInverse() * (seated * new Vector3(0.235f * side, Shoulder, 0));
            var pointing = signal != 0 && signal < 0 == side > 0;
            Reach(who, bicycle, shoulder, pointing ? shoulder + new Vector3(0.55f * side, -0.04f, 0.06f) : new Vector3(Grip.X * side, Grip.Y, Grip.Z));
        }
    }

    private void Upper(Person who, Transform3D place)
    {
        trunks.Add(place, who.Coat);
        heads.Add(place, who.Skin);
        hair.Add(place, who.Hair);
    }

    // Thigh and shin with the knee forward between hip and ankle, and the shoe.
    private void Leg(Person who, Transform3D body, Vector3 hip, Vector3 ankle)
    {
        var line = ankle - hip;
        var length = Math.Min(line.Length(), Thigh + Shin - 0.004f);
        var direction = line.Normalized();
        ankle = hip + (direction * length);
        var along = ((Thigh * Thigh) - (Shin * Shin) + (length * length)) / (2 * length);
        var out2 = MathF.Sqrt(Math.Max(0, (Thigh * Thigh) - (along * along)));
        var knee = hip + (direction * along) + ((Vector3.Back - (direction * direction.Z)).Normalized() * out2);
        Between(body, hip, knee, 1.25f, who.Trousers);
        Between(body, knee, ankle, 1.05f, who.Trousers);
        blocks.Add(body * new Transform3D(Basis.FromScale(new Vector3(0.055f, 0.045f, 0.13f)), ankle + new Vector3(0, -0.035f, 0.05f)), Shoes);
    }

    private void Reach(Person who, Transform3D body, Vector3 shoulder, Vector3 hand)
    {
        Between(body, shoulder, hand, 0.95f, who.Coat);
        blocks.Add(body * new Transform3D(Basis.FromScale(new Vector3(0.036f, 0.045f, 0.036f)), hand), who.Skin);
    }

    // A limb from one joint to the next.
    private void Between(Transform3D body, Vector3 from, Vector3 to, float thick, Color colour)
    {
        var up = from - to;
        var side = Vector3.Right;
        var front = side.Cross(up).Normalized();
        side = up.Cross(front).Normalized();
        limbs.Add(body * new Transform3D(new Basis(side * thick, up, front * thick), from), colour);
    }

    // --- The parts, white where they take a person's colour. A figure is 1.75 m tall and looks along +Z.
    private static MeshBuilder Trunk()
    {
        var mesh = new MeshBuilder();
        mesh.Box(new Vector3(0, 1.13f, 0), new Vector3(0.205f, 0, 0), new Vector3(0, 0.32f, 0), new Vector3(0, 0, 0.13f), Colors.White, 0.06f);
        return mesh;
    }

    private static MeshBuilder Head()
    {
        var mesh = new MeshBuilder();
        mesh.Box(new Vector3(0, 1.60f, 0.01f), new Vector3(0.10f, 0, 0), new Vector3(0, 0.13f, 0), new Vector3(0, 0, 0.11f), Colors.White, 0.05f);
        return mesh;
    }

    private static MeshBuilder Hair()
    {
        var mesh = new MeshBuilder();
        mesh.Box(new Vector3(0, 1.69f, -0.02f), new Vector3(0.11f, 0, 0), new Vector3(0, 0.07f, 0), new Vector3(0, 0, 0.12f), Colors.White, 0.04f);
        mesh.Box(new Vector3(0, 1.62f, -0.075f), new Vector3(0.104f, 0, 0), new Vector3(0, 0.08f, 0), new Vector3(0, 0, 0.05f), Colors.White, 0.03f);
        return mesh;
    }

    // One metre long, down from the joint it hangs from; stretched to fit.
    private static MeshBuilder Limb()
    {
        var mesh = new MeshBuilder();
        mesh.Box(new Vector3(0, -0.5f, 0), new Vector3(0.058f, 0, 0), new Vector3(0, 0.54f, 0), new Vector3(0, 0, 0.058f), Colors.White, 0.018f);
        return mesh;
    }

    private static MeshBuilder Block()
    {
        var mesh = new MeshBuilder();
        mesh.Box(Vector3.Zero, Vector3.Right, Vector3.Up, Vector3.Back, Colors.White, 0.25f);
        return mesh;
    }

    // A Dutch bicycle along Z, without what turns.
    private static MeshBuilder Frame()
    {
        var mesh = new MeshBuilder();
        var seat = new Vector3(0, 0.86f, -0.25f);
        var head = new Vector3(0, 0.84f, 0.38f);
        var rear = new Vector3(0, WheelRadius, -HalfWheelBase);
        var front = new Vector3(0, WheelRadius, HalfWheelBase);
        mesh.Bar(Bracket, seat, 0.02f, Colors.White);
        mesh.Bar(Bracket, head, 0.02f, Colors.White);
        mesh.Bar(rear, Bracket, 0.016f, Colors.White);
        mesh.Bar(rear, seat, 0.015f, Colors.White);
        mesh.Bar(front, new Vector3(0, 1.02f, 0.34f), 0.02f, Colors.White);

        // The chain case and the mudguards.
        mesh.Box((rear + Bracket) / 2 + new Vector3(-0.04f, 0, 0), new Vector3(0.012f, 0, 0), new Vector3(0, 0.055f, 0), new Vector3(0, 0, 0.30f), Colors.White, 0.01f);
        foreach (var (middle, from) in new[] { (rear, 0.45f), (front, 0.2f) })
        {
            for (var i = 0; i < 4; i++)
            {
                Vector3 Guard(int k) => middle + (new Vector3(0, MathF.Sin((from + (0.55f * k)) * 1.0f), -MathF.Cos(from + (0.55f * k))) * (WheelRadius + 0.03f));
                mesh.Bar(Guard(i), Guard(i + 1), 0.016f, Colors.White);
            }
        }

        return mesh;
    }

    private static MeshBuilder Fittings()
    {
        var mesh = new MeshBuilder();
        mesh.Bar(new Vector3(0, 1.0f, 0.345f), new Vector3(0, 1.08f, 0.33f), 0.016f, Steel);
        foreach (var side in new[] { 1f, -1f })
        {
            mesh.Bar(new Vector3(0, 1.08f, 0.33f), new Vector3(0.25f * side, 1.07f, 0.32f), 0.014f, Steel);
            mesh.Bar(new Vector3(0.25f * side, 1.07f, 0.32f), new Vector3(0.27f * side, 1.05f, 0.17f), 0.018f, Rubber);
        }

        mesh.Box(new Vector3(0, 0.90f, -0.27f), new Vector3(0.08f, 0, 0), new Vector3(0, 0.035f, 0), new Vector3(0, 0, 0.13f), Rubber, 0.02f);
        mesh.Box(new Vector3(0, 0.75f, -0.60f), new Vector3(0.07f, 0, 0), new Vector3(0, 0.012f, 0), new Vector3(0, 0, 0.19f), Steel);
        mesh.Box(new Vector3(0, 0.93f, 0.42f), new Vector3(0.035f, 0, 0), new Vector3(0, 0.035f, 0), new Vector3(0, 0, 0.03f), new Color(0.93f, 0.92f, 0.86f), 0.01f);
        mesh.Box(new Vector3(0, 0.68f, -0.80f), new Vector3(0.035f, 0, 0), new Vector3(0, 0.02f, 0), new Vector3(0, 0, 0.012f), new Color(0.72f, 0.16f, 0.12f));
        return mesh;
    }

    // A wheel round the X axis, its hub at the origin.
    private static MeshBuilder Wheel()
    {
        const int sides = 16;
        const float tyre = 0.042f;
        const float half = 0.018f;
        var mesh = new MeshBuilder();
        Vector3 Round(float turn, float radius) => new(0, MathF.Cos(turn * Mathf.Tau) * radius, MathF.Sin(turn * Mathf.Tau) * radius);
        for (var i = 0; i < sides; i++)
        {
            var (a, b) = (i / (float)sides, (i + 1) / (float)sides);
            foreach (var x in new[] { -half, half })
            {
                var out3 = Vector3.Right * x;
                mesh.Quad(Round(a, WheelRadius) + out3, Round(b, WheelRadius) + out3, Round(b, WheelRadius - tyre) + out3, Round(a, WheelRadius - tyre) + out3, Rubber, out3);
            }

            var across = Vector3.Right * half;
            mesh.Quad(Round(a, WheelRadius) + across, Round(b, WheelRadius) + across, Round(b, WheelRadius) - across, Round(a, WheelRadius) - across, Rubber, Round((a + b) / 2, 1));
        }

        for (var i = 0; i < 5; i++)
        {
            mesh.Bar(Round(i / 5f, 0.02f), Round(i / 5f, WheelRadius - tyre), 0.006f, Steel);
        }

        return mesh;
    }
}
