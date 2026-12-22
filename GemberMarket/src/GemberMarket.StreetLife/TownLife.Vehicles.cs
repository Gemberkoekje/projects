namespace GemberMarket.StreetLife;

/// <content>How everybody gives way to the scripted vehicles, whose moves are fixed.</content>
public sealed partial class TownLife
{
    // Whoever drives within this distance before a scripted vehicle, on its way, has to keep going.
    private const float HurryWithin = 60;
    private const float NearVehicle = 75;

    private void HurryBeforeVehicles()
    {
        if (vehicles.Count == 0)
        {
            return;
        }

        foreach (var who in moving)
        {
            who.Hurried = false;
        }

        foreach (var vehicle in vehicles)
        {
            var now = vehicle.At(Time);
            if (!now.Present)
            {
                continue;
            }

            foreach (var who in moving.Where(w => w.Kind != TravellerKind.Walker))
            {
                var at = who.Way.Line.PointAt(who.Along);
                if (Vector2.DistanceSquared(at, now.Front) > HurryWithin * HurryWithin)
                {
                    continue;
                }

                var forward = who.Way.Line.DirectionAt(who.Along);
                for (var ahead = 0.6; ahead < 9 && !who.Hurried; ahead += 0.6)
                {
                    var then = vehicle.At(Time + ahead);
                    var heading = then.Front - then.Rear;
                    who.Hurried = then.Present && then.DistanceTo(at) < 1.9f && Vector2.Dot(forward, heading) > 0.4f * heading.Length();
                }
            }
        }
    }

    // A scripted vehicle on its way ahead: behind one that goes the same way, and not into the path of one that doesn't.
    private void StayBehindVehicles(Traveller me, float room, Action<float, float, float> mind)
    {
        foreach (var vehicle in vehicles)
        {
            var now = vehicle.At(Time);
            var at = me.Way.Line.PointAt(me.Along);
            if (!now.Present || now.DistanceTo(at) > NearVehicle)
            {
                continue;
            }

            foreach (var ahead in new[] { 0, 1.2, 2.4 })
            {
                var pose = ahead > 0 ? vehicle.At(Time + ahead) : now;
                if (!pose.Present)
                {
                    continue;
                }

                var offset = 0f;
                var way = me.Way;
                for (var i = -1; i < me.Ahead.Count; i++)
                {
                    way = i < 0 ? me.Way : me.Ahead[i];
                    foreach (var point in new[] { pose.Rear, (pose.Rear + pose.Front) / 2, pose.Front })
                    {
                        var (along, away) = way.Line.Project(point);
                        if (away > me.HalfWidth + pose.HalfWidth + 0.3f || offset + along <= me.Along)
                        {
                            continue;
                        }

                        var heading = Vector2.Normalize(pose.Front - pose.Rear);
                        var same = Vector2.Dot(heading, way.Line.DirectionAt(along));
                        if (ahead > 0 && (same > 0.7f || me.Hurried))
                        {
                            continue;
                        }

                        var behind = point == pose.Rear && same > 0.7f ? pose.ClearBehind : 0;
                        mind(offset + along - behind - me.Front, ahead > 0 ? 0 : pose.Speed * Math.Max(0, same), room);
                    }

                    offset += way.Length;
                    if (offset - me.Along > NearVehicle)
                    {
                        break;
                    }
                }
            }
        }
    }

    // Whether a turn that starts now would come too close to where a scripted vehicle will be.
    private bool MeetsVehicle(Traveller me, Way turn, float far)
    {
        if (me.Hurried)
        {
            return false;
        }

        foreach (var vehicle in vehicles)
        {
            var now = vehicle.At(Time);
            if (!now.Present || Vector2.Distance(now.Front, turn.Line.PointAt(0)) > 140)
            {
                continue;
            }

            const float tick = 0.3f;
            var speed = me.Speed;
            var along = -far;
            for (var ahead = 0f; ahead < 14; ahead += tick)
            {
                speed = Math.Min(speed + (1.2f * tick), turn.SpeedAt(Math.Max(0, along)) * 0.95f);
                along += speed * tick;
                if (along - (me.Length / 2) > turn.Length + 1)
                {
                    break;
                }

                if (along + (me.Length / 2) < 0)
                {
                    continue;
                }

                foreach (var part in new[] { -me.Length / 3, me.Length / 3 })
                {
                    var place = along + part;
                    var point = place < 0 ? turn.Line.PointAt(0) + (turn.Line.DirectionAt(0) * place)
                        : place > turn.Length ? turn.Next[0].Line.PointAt(place - turn.Length)
                        : turn.Line.PointAt(place);
                    foreach (var margin in new[] { -0.9f, 0, 1.4f })
                    {
                        var pose = vehicle.At(Time + ahead + margin);
                        if (pose.Present && pose.DistanceTo(point) < me.HalfWidth + pose.HalfWidth + 0.6f)
                        {
                            return true;
                        }
                    }
                }
            }
        }

        return false;
    }

    // Notes who touches a scripted vehicle or person all the same.
    private void LookOutForVehicles()
    {
        foreach (var vehicle in vehicles.Concat(people))
        {
            var pose = vehicle.At(Time);
            if (!pose.Present)
            {
                continue;
            }

            foreach (var who in moving)
            {
                if (vehicle.OnFoot && who.Kind != TravellerKind.Walker)
                {
                    continue;
                }

                var line = who.Way.Line;
                var middle = line.PointAt(who.Along);
                if (Vector2.DistanceSquared(middle, pose.Front) > 200)
                {
                    continue;
                }

                var forward = line.DirectionAt(who.Along);
                middle += WayLine.Right(forward) * who.Side;
                var half = Math.Max(0, (who.Length / 2) - who.HalfWidth);
                var touch = who.HalfWidth + pose.HalfWidth - 0.05f;
                if (pose.DistanceTo(middle) < touch || pose.DistanceTo(middle + (forward * half)) < touch || pose.DistanceTo(middle - (forward * half)) < touch)
                {
                    inTheWay.Add(who.Key);
                }
            }
        }
    }
}
