using GemberFit.core.Training;

namespace GemberFit.core.Planning;

/// <summary>
/// Lays out a session (PLAN.md D38): warm-up, then push, legs, pull, hinge and core (calves from 20
/// minutes) in rounds with rest, then cool-down. After the first round, sets are added, a partial
/// last round included, while the length in whole minutes stays within the minutes asked. With
/// today's sets that shows the minutes asked or one less.
/// </summary>
internal static class SessionBuilder
{
    /// <summary>A guard: no session has more rounds than this.</summary>
    private const int MaxRounds = 20;

    /// <summary>Today's proposal.</summary>
    /// <param name="day">The day.</param>
    /// <param name="minutes">The minutes asked.</param>
    /// <returns>The session.</returns>
    public static PlannedSession Proposal(PlanDay day, int minutes)
    {
        var items = Patterns(day.Settings, minutes)
            .Select(pattern => ExerciseFor(day, pattern))
            .Select(exercise => Item(day, exercise, Targets.For(exercise, day)))
            .ToArray();
        return Lay(day, SessionVariant.Proposal, minutes, items);
    }

    /// <summary>"Lichter maken": the easier version of each exercise, for 10 minutes (D38).</summary>
    /// <param name="day">The day.</param>
    /// <returns>The session.</returns>
    public static PlannedSession Lighter(PlanDay day)
    {
        var minutes = day.Settings.LighterMinutes;
        var items = Patterns(day.Settings, minutes)
            .Select(pattern => ExerciseFor(day, pattern))
            .Select(exercise => Easier(day, exercise, Targets.For(exercise, day)))
            .Select(easier => Item(day, easier.Exercise, easier.Target))
            .ToArray();
        return Lay(day, SessionVariant.Lighter, minutes, items);
    }

    private static IEnumerable<Pattern> Patterns(PlanSettings settings, int minutes)
    {
        yield return Pattern.Push;
        yield return Pattern.Legs;
        yield return Pattern.Pull;
        yield return Pattern.Hinge;
        yield return Pattern.Core;
        if (minutes >= settings.CalvesFromMinutes)
        {
            yield return Pattern.Calves;
        }
    }

    /// <summary>The ladder's current rung, or the one below it on the third day in a row (D38), with the user's equipment (D46).</summary>
    private static Exercise ExerciseFor(PlanDay day, Pattern pattern)
    {
        var current = day.Library.StartOf(pattern, day.Gear);
        var repeated = Enumerable.Range(1, day.Settings.RepeatDays).All(back => day.PlayedOn(current.Id, day.Today.AddDays(-back)));
        return repeated ? day.Library.Easier(current, day.Gear) : current;
    }

    private static PlanItem Item(PlanDay day, Exercise exercise, int target)
    {
        var easier = Easier(day, exercise, target);
        return new PlanItem
        {
            Exercise = PlanExercise.Of(exercise, target, day.Gear),
            Easier = PlanExercise.Of(easier.Exercise, easier.Target, day.Gear),
        };
    }

    /// <summary>The rung below with its own target, or at the bottom the same exercise at 60% of the target (D38).</summary>
    private static (Exercise Exercise, int Target) Easier(PlanDay day, Exercise exercise, int target)
    {
        var below = day.Library.Easier(exercise, day.Gear);
        return below.Id == exercise.Id
            ? (exercise, Math.Max(1, (int)Math.Round(target * day.Settings.LighterShare, MidpointRounding.AwayFromZero)))
            : (below, Targets.For(below, day));
    }

    private static PlannedSession Lay(PlanDay day, SessionVariant variant, int minutes, PlanItem[] items)
    {
        var settings = day.Settings;
        var goal = minutes * 60;
        var elapsed = settings.WarmUpSeconds + settings.CoolDownSeconds;
        var warmUp = PlanExercise.Of(day.Library.StartOf(Pattern.Cardio, day.Gear), settings.WarmUpSeconds, day.Gear);
        var coolDown = PlanExercise.Of(day.Library.StartOf(Pattern.CoolDown, day.Gear), settings.CoolDownSeconds, day.Gear);
        var steps = new List<PlanStep> { new PlanStep { Kind = PlanStepKind.WarmUp, Seconds = settings.WarmUpSeconds, ExerciseId = warmUp.Id } };
        var sets = new int[items.Length];
        var round = 1;
        var lastRound = 1;
        var index = 0;
        while (round <= MaxRounds)
        {
            var rest = RestBefore(first: steps.Count == 1, index, settings);
            var set = SetSeconds(items[index].Exercise, settings);
            var next = elapsed + rest + set;

            // The first round is always whole; after it, a set may not round the length above the goal.
            if (round > 1 && next >= goal + 30)
            {
                break;
            }

            if (rest > 0)
            {
                steps.Add(new PlanStep { Kind = PlanStepKind.Rest, Seconds = rest });
            }

            sets[index]++;
            steps.Add(new PlanStep { Kind = PlanStepKind.Set, Seconds = set, ExerciseId = items[index].Exercise.Id, Round = round, Set = sets[index] });
            elapsed = next;
            lastRound = round;
            index = (index + 1) % items.Length;
            round += index == 0 ? 1 : 0;
        }

        steps.Add(new PlanStep { Kind = PlanStepKind.CoolDown, Seconds = settings.CoolDownSeconds, ExerciseId = coolDown.Id });
        return new PlannedSession
        {
            Variant = variant,
            Minutes = (int)Math.Round(elapsed / 60.0, MidpointRounding.AwayFromZero),
            Seconds = elapsed,
            Rounds = lastRound,
            WarmUp = warmUp,
            CoolDown = coolDown,
            Items = items.Select((item, i) => item with { Sets = sets[i] }).ToArray(),
            Steps = steps,
        };
    }

    /// <summary>Rest comes before every set but the first: a minute after a round, else 30 seconds.</summary>
    private static int RestBefore(bool first, int index, PlanSettings settings)
    {
        if (first)
        {
            return 0;
        }

        return index == 0 ? settings.RoundRestSeconds : settings.RestSeconds;
    }

    /// <summary>3 seconds a repetition (per exercise) or its seconds, both sides when one-sided, plus 10 to get ready (D38).</summary>
    private static int SetSeconds(PlanExercise exercise, PlanSettings settings)
    {
        var work = exercise.Metric == Metric.Reps ? exercise.Target * exercise.SecondsPerRep : exercise.Target;
        return (work * (exercise.PerSide ? 2 : 1)) + settings.GetReadySeconds;
    }
}
