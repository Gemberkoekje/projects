using GemberMarket.Presentation.World.Geometry;
using GemberMarket.Presentation.World.Rules;
using GemberMarket.Presentation.World.Streets;
using GemberMarket.StreetLife;
using Godot;

namespace GemberMarket.Presentation.World.Props;

/// <summary>Parks cars of the kit's own models in the car parks' bays. They stand still; the moving ones are in Life/.</summary>
internal static class ParkedCars
{
    private const string Body = "Body";
    private const string Wheel = "Wheel";
    private const float WheelInside = 0.105f;

    /// <summary>Adds a car to as many bays as the chance says.</summary>
    /// <param name="parent">The node to add to.</param>
    /// <param name="bays">The bays: each one's middle and the way its car looks.</param>
    /// <param name="cars">The models, with how often each is seen and its paints.</param>
    /// <param name="chance">The chance that a bay is taken.</param>
    /// <param name="models">The model library.</param>
    /// <returns>How many cars there are.</returns>
    /// <exception cref="InvalidDataException">A model lacks its body or wheel.</exception>
    public static int Build(Node3D parent, IReadOnlyList<(Vector2 At, Vector2 Forward)> bays, IReadOnlyList<CarRule> cars, double chance, ModelLibrary models)
    {
        ArgumentNullException.ThrowIfNull(parent);
        ArgumentNullException.ThrowIfNull(bays);
        ArgumentNullException.ThrowIfNull(cars);
        ArgumentNullException.ThrowIfNull(models);
        var weights = cars.Select((car, i) => KeyValuePair.Create(i, car.Weight)).ToList();
        var bodies = cars.Select(_ => (Places: new List<Transform3D>(), Paints: new List<Color>())).ToArray();
        for (var i = 0; i < bays.Count; i++)
        {
            var random = StableRandom.For("parked", i, "car");
            if (!random.Chance(chance))
            {
                continue;
            }

            // Nose in or tail in, and never quite in the middle.
            var kind = random.Weighted(weights);
            var forward = (random.Chance(0.7) ? bays[i].Forward : -bays[i].Forward).Rotated(random.Range(-0.035, 0.035));
            var at = bays[i].At + (forward * random.Range(-0.25, 0.25)) + (new Vector2(-forward.Y, forward.X) * random.Range(-0.12, 0.12));
            bodies[kind].Places.Add(new Transform3D(Basis.LookingAt(Polygons.To3(forward), Vector3.Up, true), Polygons.To3(at, Layers.Yard)));
            bodies[kind].Paints.Add(Palette.Parse(random.Pick(cars[kind].Paints)));
        }

        for (var kind = 0; kind < cars.Count; kind++)
        {
            var (car, places) = (cars[kind], bodies[kind].Places);
            var meshes = models.Meshes(car.Model);
            if (!meshes.TryGetValue(Body, out var body) || !meshes.TryGetValue(Wheel, out var wheel))
            {
                throw new InvalidDataException($"Model '{car.Model}' needs the parts '{Body}' and '{Wheel}'.");
            }

            var radius = wheel.GetAabb().Size.Y / 2;
            var turned = new Basis(Vector3.Up, Mathf.Pi);
            var wheels = places.SelectMany(p => Enumerable.Range(0, 4).Select(i =>
            {
                var (left, front) = (i % 2 == 0, i < 2);
                var place = new Vector3((left ? 1 : -1) * ((float)(car.Width / 2) - WheelInside), radius, (front ? 1 : -1) * (float)car.WheelBase / 2);
                return new Transform3D(left ? p.Basis : p.Basis * turned, p * place);
            })).ToList();
            Scatter.Add(parent, $"Parked {car.Model}", CarPaint.Painted(body), places, bodies[kind].Paints);
            Scatter.Add(parent, $"Parked {car.Model} wheels", (ArrayMesh)wheel, wheels, []);
        }

        return bodies.Sum(b => b.Places.Count);
    }
}
