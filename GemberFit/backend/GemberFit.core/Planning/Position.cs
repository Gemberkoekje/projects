namespace GemberFit.core.Planning;

/// <summary>Where the body is during an exercise. Never the floor (the brief's library rules).</summary>
public enum Position
{
    /// <summary>Not set: never in the library.</summary>
    None = 0,

    /// <summary>Standing.</summary>
    Standing = 1,

    /// <summary>On or at a chair.</summary>
    Chair = 2,

    /// <summary>Lying on the bed.</summary>
    Bed = 3,

    /// <summary>Outside (slice 4).</summary>
    Outdoor = 4,
}
