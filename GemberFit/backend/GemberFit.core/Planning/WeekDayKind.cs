namespace GemberFit.core.Planning;

/// <summary>A day in the week on Vandaag (PLAN.md D58): what was done, or what the layout expects (D56).</summary>
public enum WeekDayKind
{
    /// <summary>An earlier day without a session.</summary>
    None = 0,

    /// <summary>"kracht": an indoor session.</summary>
    Strength = 1,

    /// <summary>"buiten": a walk.</summary>
    Walk = 2,

    /// <summary>Today is a rest day.</summary>
    Rest = 3,
}
