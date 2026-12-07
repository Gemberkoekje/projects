namespace GemberFit.core.Training;

/// <summary>Sorts the variants into the two kinds of session the week balances (PLAN.md D54, D56).</summary>
public static class SessionVariants
{
    /// <summary>Whether a session was outdoors.</summary>
    /// <param name="variant">The variant.</param>
    /// <returns>True for a walk or a lighter walk; false for every indoor session.</returns>
    public static bool IsWalk(this SessionVariant variant) => variant is SessionVariant.Walk or SessionVariant.LighterWalk;
}
