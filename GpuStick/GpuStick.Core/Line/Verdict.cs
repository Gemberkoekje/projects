namespace GpuStick.Core.Line;

/// <summary>What a waiting job hears.</summary>
public enum Verdict
{
    /// <summary>Nothing yet.</summary>
    None = 0,

    /// <summary>It is in line.</summary>
    Wait = 1,

    /// <summary>It has the GPU now.</summary>
    Go = 2,

    /// <summary>The user has the GPU: the session must ask.</summary>
    Ask = 3,

    /// <summary>The same work was asked for again with the user's OK, so this one is no longer needed.</summary>
    Replaced = 4,

    /// <summary>It can start on the second PC now.</summary>
    GoThere = 5,
}
