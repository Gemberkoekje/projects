namespace GemberFit.core.Planning;

/// <summary>The dot in front of a reason on Vandaag (PLAN.md D40).</summary>
public enum ReasonTone
{
    /// <summary>Not set.</summary>
    None = 0,

    /// <summary>It lowers today's readiness or session: ginger.</summary>
    Lowers = 1,

    /// <summary>Normal: teal.</summary>
    Normal = 2,

    /// <summary>A note about the data: grey.</summary>
    Note = 3,
}
