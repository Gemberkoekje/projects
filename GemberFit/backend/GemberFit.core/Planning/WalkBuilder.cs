using GemberFit.core.Training;

namespace GemberFit.core.Planning;

/// <summary>
/// Lays out a walk (PLAN.md D53): 3 minutes easy, then 2 brisk and 3 easy, repeated, with the last
/// easy stretch taking what is left over. A walk under 11 minutes is easy all the way.
/// </summary>
internal static class WalkBuilder
{
    /// <summary>Today's walk.</summary>
    /// <param name="settings">The planner's numbers.</param>
    /// <param name="minutes">Its minutes.</param>
    /// <returns>The walk.</returns>
    public static PlannedWalk Walk(PlanSettings settings, int minutes)
    {
        if (minutes < settings.WalkBriskFromMinutes)
        {
            return Easy(SessionVariant.Walk, minutes);
        }

        var easy = settings.WalkEasyMinutes;
        var brisk = settings.WalkBriskMinutes;
        var rounds = (minutes - easy) / (brisk + easy);
        var left = minutes - easy - (rounds * (brisk + easy));
        var stretches = new List<WalkStretch> { Stretch(WalkPace.Easy, easy) };
        for (var round = 1; round <= rounds; round++)
        {
            stretches.Add(Stretch(WalkPace.Brisk, brisk));
            stretches.Add(Stretch(WalkPace.Easy, round == rounds ? easy + left : easy));
        }

        return new PlannedWalk { Variant = SessionVariant.Walk, Minutes = minutes, Seconds = minutes * 60, Stretches = stretches };
    }

    /// <summary>"Lichter maken" outdoors: an easy walk of 10 minutes.</summary>
    /// <param name="settings">The planner's numbers.</param>
    /// <returns>The walk.</returns>
    public static PlannedWalk Lighter(PlanSettings settings) => Easy(SessionVariant.LighterWalk, settings.LighterWalkMinutes);

    private static PlannedWalk Easy(SessionVariant variant, int minutes) => new PlannedWalk
    {
        Variant = variant,
        Minutes = minutes,
        Seconds = minutes * 60,
        Stretches = [Stretch(WalkPace.Easy, minutes)],
    };

    private static WalkStretch Stretch(WalkPace pace, int minutes) => new WalkStretch { Pace = pace, Seconds = minutes * 60 };
}
