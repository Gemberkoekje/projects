namespace Zeef.core.Enums;

/// <summary>How a result that passed the hard rejects is shown, by its score (DESIGN.md 4.2).</summary>
public enum Badge
{
    /// <summary>Not scored.</summary>
    None = 0,

    /// <summary>Below the orange threshold: behind "Toon meer".</summary>
    Hidden = 1,

    /// <summary>Worth a look.</summary>
    Orange = 2,

    /// <summary>The good ones.</summary>
    Green = 3,
}
