namespace Klaverjas.core.Enums;

/// <summary>A place at the table, seen from the writer with the score sheet in front (D18).</summary>
public enum Plek
{
    /// <summary>Not set.</summary>
    None = 0,

    /// <summary>The opponent to the writer's left.</summary>
    Links = 1,

    /// <summary>Across the table: the writer's partner.</summary>
    Overkant = 2,

    /// <summary>The opponent to the writer's right.</summary>
    Rechts = 3,

    /// <summary>The writer, the first Wij on the sheet.</summary>
    Schrijver = 4,
}
