using GemberFit.core.Training;

namespace GemberFit.core.Planning;

/// <summary>
/// An exercise's target from the session logs (PLAN.md D45): what you did, not what was asked.
/// Going up comes in slice 5.
/// </summary>
internal static class Targets
{
    /// <summary>
    /// The target: the bottom of the range at first; after that the planned target of the last
    /// proposal that played it, or the best set of that session when every set stayed under it.
    /// Lighter sessions and "Makkelijker" sets don't count. A "Makkelijker" set is one of another
    /// exercise, or at the bottom of a ladder one of the same exercise with a lower target (D38).
    /// </summary>
    /// <param name="exercise">The exercise.</param>
    /// <param name="day">The day being planned.</param>
    /// <returns>At least 1, possibly under the bottom of the range.</returns>
    public static int For(Exercise exercise, PlanDay day)
    {
        foreach (var session in day.Sessions.Reverse().Where(session => session.Variant == SessionVariant.Proposal))
        {
            var log = session.Exercises.FirstOrDefault(played => played.ExerciseId == exercise.Id);
            SetLog[] own = log is null ? [] : log.Sets.Where(set => set.ExerciseId == exercise.Id && set.Target >= log.Target).ToArray();
            if (own.Length > 0)
            {
                var best = own.Max(set => set.Done);
                return Math.Max(1, best < log.Target ? best : log.Target);
            }
        }

        return exercise.Min;
    }
}
