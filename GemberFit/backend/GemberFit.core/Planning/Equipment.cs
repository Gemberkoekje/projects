namespace GemberFit.core.Planning;

/// <summary>What an exercise needs (the brief's library rules, plus a table for its push ladder).</summary>
public enum Equipment
{
    /// <summary>Not set: never in the library.</summary>
    None = 0,

    /// <summary>Nothing at all.</summary>
    Nothing = 1,

    /// <summary>A sturdy chair.</summary>
    Chair = 2,

    /// <summary>The kitchen counter.</summary>
    Counter = 3,

    /// <summary>A wall.</summary>
    Wall = 4,

    /// <summary>A sturdy table: the brief's push ladder uses one, though its equipment list leaves it out.</summary>
    Table = 5,

    /// <summary>A resistance band.</summary>
    Band = 6,

    /// <summary>A resistance band in a door anchor.</summary>
    BandWithDoorAnchor = 7,

    /// <summary>An exercise mat on the floor (D46).</summary>
    Mat = 8,

    /// <summary>A flexible fitness ring, squeezed or pulled apart (D46).</summary>
    Ring = 9,
}
