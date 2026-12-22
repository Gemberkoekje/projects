namespace GemberMarket.StreetLife;

/// <content>How people walk: behind each other on the pavement, and over the road when nothing comes.</content>
public sealed partial class TownLife
{
    // Once somebody has waited this many seconds at the kerb, cars that haven't started their turn let them cross.
    private const float Patience = 5;

    // How many people are on the road, and how long the first has waited beside it, by junction and arm.
    private readonly int[][] crossing;
    private readonly float[][] waiting;

    private void DecideOnFoot(Traveller me, int place)
    {
        var way = me.Way;
        var wanted = me.Pace;
        if (way.Kind == WayKind.Crossing)
        {
            var kerb = Math.Max(0.1f, way.Road.From - FootwayBuilder.WaitBack);
            if (!me.MayGo && me.Along < way.Road.From + 0.3f)
            {
                if (kerb - me.Along < 1.2f && MayCross(me))
                {
                    me.MayGo = true;
                    crossing[way.Junction][way.Arms.In]++;
                }
                else
                {
                    wanted = Math.Min(wanted, Math.Max(0, (kerb - me.Along) / 0.5f));
                }

                me.Waited = me.Speed < 0.2f ? me.Waited + Delta : me.Waited;
            }
            else if (me.MayGo && me.Along > way.Road.To + 0.3f)
            {
                StepOff(me);
            }
            else if (me.MayGo)
            {
                wanted *= 1.12f;
            }
        }

        else if (me.Ahead.Count > 0 && me.Ahead[0].Kind == WayKind.Crossing)
        {
            // Slowly to the kerb, to look first.
            var kerb = Math.Max(0.1f, me.Ahead[0].Road.From - FootwayBuilder.WaitBack);
            wanted = Math.Min(wanted, 0.35f + ((way.Length - me.Along + kerb) / 0.8f));
        }

        // Behind whoever walks ahead, on this way or at the start of the next.
        var other = place > 0 ? on[way.Index][place - 1] : me.Ahead.Count > 0 && on[me.Ahead[0].Index].Count > 0 ? on[me.Ahead[0].Index][^1] : null;
        if (other is not null)
        {
            var gap = other.Along + (place > 0 ? 0 : way.Length) - me.Along - 0.75f;
            wanted = Math.Min(wanted, gap < 0 ? 0 : (gap / 0.9f) + (other.Speed * 0.9f));
        }

        foreach (var person in people)
        {
            var pose = person.At(Time);
            if (pose.Present && (pose.DistanceTo(Look(me, 1.0f)) < 1.35f || pose.DistanceTo(Look(me, 2.1f)) < 1.2f))
            {
                wanted = 0;
            }
        }

        me.Acceleration = Math.Clamp((wanted - me.Speed) / 0.35f, -4, 1.6f);
    }

    private static Vector2 Look(Traveller me, float ahead)
    {
        var along = me.Along + ahead;
        return along > me.Way.Length && me.Ahead.Count > 0 ? me.Ahead[0].Line.PointAt(along - me.Way.Length) : me.Way.Line.PointAt(along);
    }

    private void StepOff(Traveller me)
    {
        me.MayGo = false;
        me.Waited = 0;
        crossing[me.Way.Junction][me.Way.Arms.In]--;
    }

    private void CountWaiting()
    {
        foreach (var junction in waiting)
        {
            Array.Clear(junction);
        }

        foreach (var who in moving)
        {
            if (who.Way.Kind == WayKind.Crossing && !who.MayGo && who.Along < who.Way.Road.From)
            {
                ref var longest = ref waiting[who.Way.Junction][who.Way.Arms.In];
                longest = Math.Max(longest, who.Waited);
            }
        }
    }

    private bool MayCross(Traveller me)
    {
        var way = me.Way;
        var arm = way.Arms.In;
        var seconds = ((way.Road.To - me.Along) / (me.Pace * 1.1f)) + 1.0f;
        foreach (var (who, turn) in held[way.Junction])
        {
            foreach (var (crossed, at) in turn.CrossedAt)
            {
                if (crossed == arm && who.TailPast(turn) < at + 0.8f)
                {
                    return false;
                }
            }
        }

        foreach (var lane in network.Junctions[way.Junction].Arriving)
        {
            var list = on[lane.Index];
            for (var i = 0; i < Math.Min(list.Count, 3); i++)
            {
                var who = list[i];
                if (who.Waited > Impatient && who.Ahead.Count > 0 && Crosses(who.Ahead[0], arm))
                {
                    // It has let enough people cross.
                    return false;
                }

                if (who.Ahead.Count > 0 && who.Waited <= 0 && Crosses(who.Ahead[0], arm)
                    && (who.Hurried || me.Waited < Patience || lane.Length - who.Front < who.Speed * who.Speed / 3)
                    && (lane.Length - who.Front) / Math.Max(who.Speed, 2.5f) < seconds)
                {
                    return false;
                }
            }
        }

        foreach (var vehicle in vehicles)
        {
            var now = vehicle.At(Time);
            if (!now.Present || now.DistanceTo(way.Line.PointAt(me.Along)) > 130)
            {
                continue;
            }

            for (var ahead = 0f; ahead < seconds; ahead += 0.3f)
            {
                var point = way.Line.PointAt(Math.Min(way.Road.To, me.Along + (ahead * me.Pace)));
                foreach (var margin in new[] { -0.8f, 0, 0.8f, 1.6f })
                {
                    var pose = vehicle.At(Time + ahead + margin);
                    if (pose.Present && pose.DistanceTo(point) < pose.HalfWidth + 1.1f)
                    {
                        return false;
                    }
                }
            }
        }

        return true;
    }

    private static bool Crosses(Way turn, int arm)
    {
        foreach (var (crossed, _) in turn.CrossedAt)
        {
            if (crossed == arm)
            {
                return true;
            }
        }

        return false;
    }
}
