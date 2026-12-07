namespace GemberFit.core.Training;

/// <summary>Why the stop button was pressed (the brief's <c>stop_event</c>, PLAN.md D15).</summary>
public enum StopReason
{
    /// <summary>No stop.</summary>
    None = 0,

    /// <summary>Out of breath.</summary>
    Breath = 1,

    /// <summary>Muscles too tired.</summary>
    Muscle = 2,

    /// <summary>A joint hurts.</summary>
    Joint = 3,

    /// <summary>"Duizelig, pijn op de borst of onwel": rest until "Ik voel me weer goed" (D41).</summary>
    Unwell = 4,
}
