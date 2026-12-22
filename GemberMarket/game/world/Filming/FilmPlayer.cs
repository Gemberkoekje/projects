using GemberMarket.Presentation.World.Geometry;
using GemberMarket.Presentation.World.Rules;
using GemberMarket.Presentation.World.Traffic;
using Godot;

namespace GemberMarket.Presentation.World.Filming;

/// <summary>
/// Plays a film: for any moment of it, puts the feed at the right time and the street camera where the take has it.
/// Nothing depends on what was shown before, so takes can jump through the feed and single pictures can be taken.
/// </summary>
internal sealed class FilmPlayer
{
    // The camera floats a little behind what it follows: the vehicle's place and direction, averaged over this time.
    private const double PlaceFloat = 0.5;
    private const double TurnFloat = 1.3;
    private const int FloatSteps = 8;

    // Half as high as a van, in metres.
    private const float HalfVehicle = 1.3f;

    private readonly Neighbourhood world;
    private readonly FeedPlayer feed;
    private readonly VehicleActor vehicle;
    private readonly List<Take> takes = [];

    /// <summary>Works out when every take starts.</summary>
    /// <param name="world">The built neighbourhood.</param>
    /// <param name="feed">The feed, in that world.</param>
    /// <param name="film">The film.</param>
    /// <exception cref="InvalidDataException">The film names a vehicle, a segment or a moment that the feed or the map lacks.</exception>
    public FilmPlayer(Neighbourhood world, FeedPlayer feed, FilmRule film)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(feed);
        ArgumentNullException.ThrowIfNull(film);
        this.world = world;
        this.feed = feed;
        vehicle = feed.Vehicles.FirstOrDefault(v => v.Id == film.Vehicle)
            ?? throw new InvalidDataException($"Film '{film.Id}': the feed has no vehicle '{film.Vehicle}'.");
        foreach (var rule in film.Takes)
        {
            var place = Vector3.Zero;
            if (rule.PlaceSegment.Length > 0)
            {
                var pose = world.Built.Map.PoseAt(Segment(film, rule, rule.PlaceSegment), rule.PlaceAt);
                var right = new Vector2(-(float)pose.DirectionY, (float)pose.DirectionX);
                place = Polygons.To3(Polygons.From(pose.Position) + (right * (float)rule.PlaceOffset));
            }

            takes.Add(new Take(rule, Length, Moment(film, rule) + rule.After, place));
            Length += rule.Seconds;
        }
    }

    /// <summary>A film of one take: a whole feed, the camera behind its first vehicle.</summary>
    /// <param name="feed">The feed.</param>
    /// <param name="id">Its id.</param>
    /// <returns>The film.</returns>
    public static FilmRule Following(FeedPlayer feed, string id)
    {
        ArgumentNullException.ThrowIfNull(feed);
        var drive = feed.Vehicles[0].Drive;
        return new FilmRule
        {
            Id = id,
            Name = id,
            Size = "",
            Feed = id,
            Vehicle = feed.Vehicles[0].Id,
            Takes =
            [
                new TakeRule
                {
                    Id = "whole",
                    From = TakeMoment.Leaving,
                    Seconds = drive.End - drive.Start,
                    Camera = TakeCamera.Behind,
                    Looks = [new CameraLook { Pitch = 34, Distance = 36, Ahead = 5 }],
                },
            ],
        };
    }

    /// <summary>The film's length in seconds.</summary>
    public double Length { get; }

    /// <summary>Each take's id with when it starts in the film and how long it is.</summary>
    public IEnumerable<(string Id, double Start, double Seconds)> Takes => takes.Select(t => (t.Rule.Id, t.Start, t.Rule.Seconds));

    /// <summary>The stretches of the feed that the film shows, in the feed's seconds.</summary>
    public IEnumerable<(double From, double To)> Shown => takes.Select(t => (t.Time, t.Time + t.Rule.Seconds));

    /// <summary>The moment last shown, in the feed's seconds.</summary>
    public double Time { get; private set; }

    /// <summary>Shows a moment of the film.</summary>
    /// <param name="at">Seconds from its start.</param>
    public void Show(double at)
    {
        var take = takes.LastOrDefault(t => t.Start <= at) ?? takes[0];
        var into = Math.Clamp(at - take.Start, 0, take.Rule.Seconds);
        var time = take.Time + into;
        feed.Show(time);
        Time = time;

        var look = Look(take.Rule, into / take.Rule.Seconds);
        var pose = vehicle.Drive.PoseAt(time);
        var target = take.Place;
        var yaw = (float)look.Yaw;
        if (take.Rule.Camera != TakeCamera.Place)
        {
            var (place, turn) = Float(time);
            target = Polygons.To3(place + (pose.Forward * (float)look.Ahead) + (new Vector2(pose.Forward.Y, -pose.Forward.X) * (float)look.Left));
            if (take.Rule.Camera == TakeCamera.Behind)
            {
                yaw += Mathf.RadToDeg(turn);
            }
        }

        target += Vector3.Up * (float)look.Height;
        if (take.Rule.Camera == TakeCamera.Standing)
        {
            var from = take.Place + (Vector3.Up * (float)take.Rule.PlaceHeight);
            var line = target - from;
            var flat = new Vector2(line.X, line.Z).Length();
            world.Camera.Frame(target, Mathf.RadToDeg(MathF.Atan2(-line.X, -line.Z)), Mathf.RadToDeg(MathF.Atan2(-line.Y, flat)), line.Length());
        }
        else
        {
            world.Camera.Frame(target, yaw, (float)look.Pitch, (float)look.Distance);
        }

        // The vehicle is what the film is about; only a take of a place keeps that place sharp.
        if (take.Rule.Camera != TakeCamera.Place)
        {
            world.Camera.FocusOn(Polygons.To3(pose.At, HalfVehicle));
        }

        // One setting per take: shadows that change their detail while the camera moves would crawl.
        world.FitShadows(take.Rule.Camera == TakeCamera.Standing ? 60 : (float)take.Rule.Looks.Max(l => l.Distance));
    }

    // The vehicle's place and yaw (0 north, positive to the left), averaged.
    private (Vector2 Place, float Yaw) Float(double time)
    {
        var place = Vector2.Zero;
        var direction = Vector2.Zero;
        for (var i = -FloatSteps; i <= FloatSteps; i++)
        {
            var share = i / (double)FloatSteps;
            var weight = 1.2f - (float)Math.Abs(share);
            place += vehicle.Drive.PoseAt(time + (share * PlaceFloat)).At * weight;
            direction += vehicle.Drive.PoseAt(time + (share * TurnFloat)).Forward * weight;
        }

        var weights = Enumerable.Range(-FloatSteps, (2 * FloatSteps) + 1).Sum(i => 1.2f - Math.Abs(i / (float)FloatSteps));
        return (place / weights, MathF.Atan2(-direction.X, -direction.Y));
    }

    // Between two looks an even start and stop; through more, a curve without a halt.
    private static CameraLook Look(TakeRule take, double share)
    {
        var looks = take.Looks;
        if (looks.Count == 1)
        {
            return looks[0];
        }

        if (looks.Count == 2)
        {
            var u = share * share * (3 - (2 * share));
            return Blend(looks, 0, u, (a, b, c, d, t) => b + ((c - b) * t));
        }

        var at = Math.Clamp(share, 0, 1) * (looks.Count - 1);
        var i = Math.Min((int)at, looks.Count - 2);
        return Blend(looks, i, at - i, (a, b, c, d, t) => b + (0.5 * t * (c - a + (t * ((2 * a) - (5 * b) + (4 * c) - d + (t * ((3 * (b - c)) + d - a)))))));
    }

    private static CameraLook Blend(IReadOnlyList<CameraLook> looks, int i, double t, Func<double, double, double, double, double, double> mix)
    {
        double Of(Func<CameraLook, double> value) => mix(
            value(looks[Math.Max(0, i - 1)]),
            value(looks[i]),
            value(looks[i + 1]),
            value(looks[Math.Min(looks.Count - 1, i + 2)]),
            t);
        return new CameraLook
        {
            Yaw = Of(l => l.Yaw),
            Pitch = Of(l => l.Pitch),
            Distance = Of(l => l.Distance),
            Ahead = Of(l => l.Ahead),
            Left = Of(l => l.Left),
            Height = Of(l => l.Height),
        };
    }

    private double Moment(FilmRule film, TakeRule take)
    {
        switch (take.From)
        {
            case TakeMoment.Leaving:
                return vehicle.Drive.Start;
            case TakeMoment.Unloading when vehicle.Drive.Unloading.Count > 0:
                return vehicle.Drive.Unloading[0].From;
            case TakeMoment.Passing when vehicle.Drive.TryTimeAt(Segment(film, take, take.Segment), take.At, out var time):
                return time;
            default:
                throw new InvalidDataException($"Film '{film.Id}', take '{take.Id}': vehicle '{film.Vehicle}' has no such moment ({take.From} {take.Segment}).");
        }
    }

    private int Segment(FilmRule film, TakeRule take, string id) =>
        world.Built.Map.TryGetSegment(id, out var segment)
            ? segment
            : throw new InvalidDataException($"Film '{film.Id}', take '{take.Id}': the map has no segment '{id}'.");

    // Start is in the film's seconds, Time in the feed's.
    private sealed record Take(TakeRule Rule, double Start, double Time, Vector3 Place);
}
