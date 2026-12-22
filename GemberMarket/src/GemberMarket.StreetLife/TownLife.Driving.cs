namespace GemberMarket.StreetLife;

/// <content>How cars and cyclists drive: the intelligent driver model, with rules for junctions and for overtaking.</content>
public sealed partial class TownLife
{
    // How hard they speed up and brake when nothing is the matter, in m/s²; how many seconds they keep behind another,
    // and how many metres when they stand still.
    private static readonly (float SpeedUp, float Brake, float Headway, float Room) Driver = (1.5f, 2.0f, 1.15f, 1.9f);
    private static readonly (float SpeedUp, float Brake, float Headway, float Room) Rider = (0.9f, 1.7f, 0.8f, 0.7f);
    private const float MostBraking = 7;

    // They look this far ahead, and at a junction this many seconds.
    private const float LookAhead = 90;
    private const float Impatient = 9;

    // So many of the seconds in the queue count at the line.
    private const float MostCredit = 4;

    // A car that overtakes a cyclist moves over this far, and needs this much free road.
    private const float PassingSide = -1.05f;
    private const float PassingRoom = 62;

    private void Decide(Traveller me, int place)
    {
        var way = me.Way;
        var hasToWait = HasToWait(me);
        if (hasToWait)
        {
            var left = way.Length - me.Front;
            if (left < (me.Speed * me.Speed / 3) + me.Speed + 6 && !on[way.Index].Take(place).Any(HasToWait))
            {
                Ask(me);
            }
        }

        Overtake(me, place);
        var wanted = SpeedWanted(me);
        var speedUp = wanted;
        var style = me.Kind == TravellerKind.Car ? Driver : Rider;
        var acceleration = me.Speed <= speedUp
            ? style.SpeedUp * (1 - MathF.Pow(me.Speed / Math.Max(speedUp, 0.1f), 4))
            : -Math.Min(3.5f, (me.Speed - speedUp) / 0.4f);
        var closest = 0f;
        void Mind(float gap, float speed, float room)
        {
            var brake = (me.Speed * style.Headway) + (me.Speed * (me.Speed - speed) / (2 * MathF.Sqrt(style.SpeedUp * style.Brake)));
            var share = (room + Math.Max(0, brake)) / Math.Max(gap, 0.05f);
            closest = Math.Max(closest, share * share);
        }

        LookRound(me, place, style.Room, Mind);
        me.Acceleration = Math.Clamp(acceleration - (style.SpeedUp * closest), -MostBraking, style.SpeedUp);
        if (me.Kind == TravellerKind.Car && me.Speed < 0.02f && me.Acceleration < 0.12f)
        {
            // Standing still in a queue, rather than creeping.
            me.Acceleration = 0;
            me.Speed = 0;
        }

        CountTheWait(me, hasToWait);
    }

    // Only who is at the line waits for a turn, but whoever stood in the queue before that needn't wait as long there.
    private static void CountTheWait(Traveller me, bool hasToWait)
    {
        var stands = hasToWait && me.Speed < 0.4f;
        var atLine = stands && me.Way.Length - me.Front < 4;
        if (!hasToWait)
        {
            me.Queued = 0;
        }
        else if (stands && !atLine)
        {
            me.Queued += Delta;
        }

        me.Waited = !atLine ? 0 : me.Waited > 0 ? me.Waited + Delta : Math.Clamp(me.Queued, Delta, MostCredit);
    }

    // Whether it is on a lane and hasn't got the right yet to drive on over the junction.
    private static bool HasToWait(Traveller me) =>
        me.Way.Kind is WayKind.Lane or WayKind.BikeLane && me.Ahead.Count > 0 && !me.Holds.Contains(me.Ahead[0]);

    // The speed it would drive with nobody else about: its own pace, the maximum, and the bends ahead.
    private float SpeedWanted(Traveller me)
    {
        float Own(Way way) => me.Kind == TravellerKind.Car
            ? way.MaximumSpeed * (me.Hurried ? 0.99f : me.Pace)
            : Math.Min(way.MaximumSpeed * 0.99f, me.Hurried ? Math.Max(me.Pace, 5.5f) : me.Pace);

        var speed = Math.Min(Own(me.Way), me.Way.SpeedAt(me.Along));
        var left = me.Way.Length - me.Along - (me.Speed * 0.5f);
        foreach (var next in me.Ahead)
        {
            var there = Math.Min(next.SpeedAt(0), Own(next));
            speed = Math.Min(speed, MathF.Sqrt((there * there) + (2 * 1.5f * Math.Max(0, left))));
            left += next.Length;
        }

        return speed;
    }

    // Tells about everything ahead that it has to stay behind: how far away it is, how fast it goes and how much room to leave.
    private void LookRound(Traveller me, int place, float room, Action<float, float, float> mind)
    {
        var way = me.Way;
        var found = false;
        for (var i = place - 1; i >= 0 && !found; i--)
        {
            var other = on[way.Index][i];
            if (me.Passing && other.Kind == TravellerKind.Cyclist)
            {
                continue;
            }

            mind(other.Rear - me.Front, other.Speed, room);
            found = true;
        }

        var end = way.Length;
        if (way.Kind is WayKind.Lane or WayKind.BikeLane)
        {
            if (HasToWait(me))
            {
                mind(end - me.Front, 0, 0.4f);
            }

            // Whoever has just left this lane for another turn is still in the way until its tail is round the corner.
            if (me.Ahead.Count > 0)
            {
                MindSiblings(me, me.Ahead[0], end, room, mind);
            }
        }
        else
        {
            MindSiblings(me, way, 0, room, mind);
        }

        for (var i = 0; i < me.Ahead.Count && !found && end - me.Front < LookAhead; i++)
        {
            var list = on[me.Ahead[i].Index];
            for (var k = list.Count - 1; k >= 0 && !found; k--)
            {
                if (list[k] != me)
                {
                    mind(end + list[k].Rear - me.Front, list[k].Speed, room);
                    found = true;
                }
            }

            end += me.Ahead[i].Length;
        }

        StayBehindVehicles(me, room, mind);
    }

    // Whoever took another turn from the same lane, as long as there is no room beside it; the turn starts so far ahead.
    private void MindSiblings(Traveller me, Way turn, float start, float room, Action<float, float, float> mind)
    {
        foreach (var (other, until) in turn.Siblings)
        {
            foreach (var who in on[other.Index])
            {
                if (who.Rear < until && start + who.Along > me.Along)
                {
                    mind(start + who.Rear - me.Front, who.Speed, room);
                }
            }
        }
    }

    // --- Overtaking a cyclist: over the middle of the road, when nothing comes the other way.
    private void Overtake(Traveller me, int place)
    {
        if (me.Kind != TravellerKind.Car)
        {
            return;
        }

        var way = me.Way;
        var list = on[way.Index];
        if (me.Passing)
        {
            // Too close to the junction to get past any more, it falls back behind the cyclist, if it can still brake for that.
            var late = way.Length - me.Front < 18;
            var beside = way.Kind == WayKind.Lane && list.Exists(o => o.Kind == TravellerKind.Cyclist
                && o.Rear < me.Front + (late ? 1 + (Square(Math.Max(0, me.Speed - o.Speed)) / 6) : 9)
                && o.Front > me.Rear - 2.5f);
            me.SideWanted = beside ? PassingSide : Swing(me);
            me.Passing = beside || (!late && me.Side < -0.25f);
            return;
        }

        me.SideWanted = Swing(me);
        if (way.Kind != WayKind.Lane || way.Opposite < 0 || way.Rank < 1 || place == 0 || me.Hurried
            || list[place - 1] is not { Kind: TravellerKind.Cyclist } cyclist
            || cyclist.Rear - me.Front > 14)
        {
            return;
        }

        // The way it covers until it is past, at the speed it can drive there.
        var speed = me.Pace * way.MaximumSpeed;
        var faster = speed - cyclist.Speed;
        if (faster < 1.2f)
        {
            return;
        }

        var room = Math.Max(PassingRoom, speed * (((cyclist.Front - me.Rear + 5) / faster) + 1.5f));
        if (way.Length - me.Along < room + 24 || (place > 1 && list[place - 2].Rear < me.Front + room))
        {
            return;
        }

        var opposite = on[way.Opposite];
        var from = way.Length - me.Along - (2 * room);
        var to = way.Length - me.Along + 6;
        var free = !opposite.Exists(o => o.Along > from && o.Along < to)
            && !vehicles.Exists(v => v.At(Time) is { Present: true } pose && pose.DistanceTo(way.Line.PointAt(me.Along)) < room);
        if (free)
        {
            me.Passing = true;
            me.SideWanted = PassingSide;
        }
    }

    private static float Square(float value) => value * value;

    // Out for a sharp corner, from a little before it.
    private static float Swing(Traveller me) =>
        me.Way.Kind == WayKind.Turn ? me.Way.Swing
        : me.Ahead.Count > 0 && me.Way.Length - me.Along < 13 ? me.Ahead[0].Swing
        : 0;

    // --- Junctions: before it drives into one, a traveller asks for its turn, and keeps it until it is out again.
    private void Ask(Traveller me)
    {
        // Where the next lane is too short to wait on, it asks for the turn after that as well.
        var far = me.Way.Length - me.Along;
        var may = true;
        var last = 0;
        for (var i = 0; i < me.Ahead.Count && may; i += 2)
        {
            // Not behind somebody who had to stop on a short lane all the same.
            var between = me.Ahead[i + 1];
            may = MayDrive(me, me.Ahead[i], far) && (between.Length >= ShortLane || !on[between.Index].Exists(HasToWait));
            far += me.Ahead[i].Length + me.Ahead[i + 1].Length;
            last = i;
        }

        var turn = me.Ahead[last];
        if (may && !IsFull(me, turn))
        {
            for (var i = 0; i <= last; i += 2)
            {
                me.Holds.Add(me.Ahead[i]);
                held[me.Ahead[i].Junction].Add((me, me.Ahead[i]));
            }
        }
        else if (me.Waited > Impatient && me.Way.Next.Count > 1 && IsFull(me, turn))
        {
            // The road it wanted is at a standstill: another way round, then.
            me.Waited = 0;
            Choose(me, me.Ahead[0]);
        }
    }

    private bool MayDrive(Traveller me, Way turn, float far)
    {
        var here = held[turn.Junction];
        foreach (var conflict in turn.Conflicts)
        {
            foreach (var (who, theirs) in here)
            {
                if (theirs == conflict.Other && who != me && who.TailPast(theirs) < conflict.ClearAt)
                {
                    return false;
                }
            }

            if (me.Hurried)
            {
                continue;
            }

            if (me.Way.Length >= ShortLane && HasWaitedLong(conflict.Other, Math.Max(me.Waited, Impatient)))
            {
                // Somebody has been trying to get over this junction for too long: their turn now.
                return false;
            }

            // How long until its tail is out of the way of whoever goes first there.
            var clear = ((far + conflict.MineTo + (me.Length / 2)) / Math.Max(me.Speed, 3.2f)) + 0.8f;
            if ((conflict.OtherFirst && me.Waited < Impatient * 2) || HasHurried(conflict.Other))
            {
                if (IsComing(conflict.Other, HasHurried(conflict.Other) ? clear + 4 : clear))
                {
                    return false;
                }
            }
        }

        if (!me.Hurried)
        {
            foreach (var (arm, _) in turn.CrossedAt)
            {
                if (crossing[turn.Junction][arm] > 0 || (waiting[turn.Junction][arm] > Patience && me.Waited < Impatient))
                {
                    return false;
                }
            }
        }
        else if (turn.CrossedAt.Any(c => crossing[turn.Junction][c.Arm] > 0))
        {
            return false;
        }

        return !MeetsVehicle(me, turn, far);
    }

    // Nobody drives into a junction they can't get out of.
    private bool IsFull(Traveller me, Way turn)
    {
        if (turn.Conflicts.Count == 0)
        {
            return false;
        }

        var target = turn.Next[0];
        var room = on[target.Index].Count > 0 && on[target.Index][^1] is var last && last.Speed < 2.5f ? last.Rear : float.MaxValue;
        foreach (var (who, theirs) in held[turn.Junction])
        {
            if (who != me && theirs.Next[0] == target && who.Way != target)
            {
                room -= who.Length + 2.2f;
            }
        }

        return room < me.Length + 1.8f;
    }

    // Whether anybody comes for a turn within so many seconds.
    private bool IsComing(Way turn, float seconds)
    {
        foreach (var (lane, far) in feeders[turn.Index])
        {
            var list = on[lane.Index];
            for (var i = 0; i < Math.Min(list.Count, 3); i++)
            {
                var who = list[i];
                if ((who.Waited < 2.5f || who.Hurried) && who.Ahead.Contains(turn) && !who.Holds.Contains(turn)
                    && (lane.Length + far - who.Front) / Math.Max(who.Speed, 2.5f) < seconds)
                {
                    return true;
                }
            }

            foreach (var before in far > 0 || list.Count > 0 ? [] : lane.Previous)
            {
                // Round the last corner, and nobody knows yet where they will go.
                var there = on[before.Index];
                if (there.Count > 0 && (lane.Length + before.Length - there[0].Front) / Math.Max(there[0].Speed, 2.5f) < seconds)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private bool HasWaitedLong(Way turn, float seconds)
    {
        foreach (var (lane, _) in feeders[turn.Index])
        {
            // Two who came at the same moment would else both think that the other was first.
            if (on[lane.Index].Count > 0 && on[lane.Index][0] is var who && who.Waited > seconds + (2 * Delta) && who.Ahead.Contains(turn) && !IsFull(who, who.Ahead[^2]))
            {
                return true;
            }
        }

        return false;
    }

    private bool HasHurried(Way turn)
    {
        foreach (var (lane, _) in feeders[turn.Index])
        {
            foreach (var who in on[lane.Index])
            {
                if (who.Hurried && who.Ahead.Contains(turn))
                {
                    return true;
                }
            }
        }

        return false;
    }
}
