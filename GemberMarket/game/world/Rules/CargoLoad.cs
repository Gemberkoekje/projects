namespace GemberMarket.Presentation.World.Rules;

/// <summary>What a roll cage carries, as the roll-cage model can show it.</summary>
internal enum CargoLoad
{
    None = 0,

    /// <summary>Nothing: an empty cage.</summary>
    Empty,

    /// <summary>Cartons and trays of ambient lines.</summary>
    Ambient,

    /// <summary>Crates of milk and yoghurt.</summary>
    Chilled,
}
