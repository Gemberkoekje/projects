namespace GemberFit.core.Planning;

/// <summary>A movement pattern: one ladder of the library (PLAN.md D39).</summary>
public enum Pattern
{
    /// <summary>No pattern: never in the library.</summary>
    None = 0,

    /// <summary>Pushing away, from wall push-ups up.</summary>
    Push = 1,

    /// <summary>Legs, from standing up out of a chair.</summary>
    Legs = 2,

    /// <summary>Pulling towards you, with a band.</summary>
    Pull = 3,

    /// <summary>Bending at the hips, from a bridge.</summary>
    Hinge = 4,

    /// <summary>Holding the trunk still, from a wall plank.</summary>
    Core = 5,

    /// <summary>Calf raises; in a session from 20 minutes (D38).</summary>
    Calves = 6,

    /// <summary>Easy cardio: the warm-up (D38).</summary>
    Cardio = 7,

    /// <summary>The cool-down (D38).</summary>
    CoolDown = 8,
}
