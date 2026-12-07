namespace GemberFit.core.Planning;

/// <summary>Where the body is during an exercise. The floor only on a mat (the brief's rules, D46).</summary>
public enum Position
{
    /// <summary>Not set: never in the library.</summary>
    None = 0,

    /// <summary>Standing.</summary>
    Standing = 1,

    /// <summary>On or at a chair.</summary>
    Chair = 2,

    /// <summary>Lying down: on the bed, or on the mat when the user has one (D46).</summary>
    Bed = 3,

    /// <summary>Outside (slice 4).</summary>
    Outdoor = 4,

    /// <summary>On the floor, on the mat: only with a mat (D46).</summary>
    Floor = 5,
}
