namespace GemberMarket.Presentation.World.Traffic;

/// <summary>What an <see cref="Edge"/> of the decorative traffic's network is.</summary>
internal enum EdgeKind
{
    None = 0,

    /// <summary>A lane of a carriageway, for cars and cyclists.</summary>
    Lane,

    /// <summary>A bike lane, for cyclists only.</summary>
    BikeLane,

    /// <summary>A path across a junction from one lane to another.</summary>
    Connector,
}
