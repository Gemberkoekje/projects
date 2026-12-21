namespace Zeef.core.Enums;

/// <summary>
/// How far an indexer is trusted for the software path (DESIGN.md 4.1). Only <see cref="Curated"/>
/// and <see cref="Private"/> indexers may deliver software; an indexer nobody rated counts as
/// <see cref="Open"/>.
/// </summary>
public enum IndexerTier
{
    /// <summary>Not rated: treated as <see cref="Open"/>.</summary>
    None = 0,

    /// <summary>A public indexer anyone can upload to. Not used for software.</summary>
    Open = 1,

    /// <summary>A public indexer with verified uploaders. +15.</summary>
    Curated = 2,

    /// <summary>A private tracker. +40.</summary>
    Private = 3,

    /// <summary>Never queried at all.</summary>
    Blocked = 4,
}
