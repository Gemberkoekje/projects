namespace GemberMarket.Core.Traffic;

/// <summary>What an incident is (BUILD_BRIEF §6.3); it decides whether the incident was foreseeable.</summary>
public enum IncidentKind
{
    /// <summary>Not set.</summary>
    None,
    /// <summary>Sudden and unforeseeable: a capacity cut, reported by the news radio.</summary>
    Accident,
    /// <summary>Announced days ahead, so foreseeable.</summary>
    Roadworks,
    /// <summary>A market day or a football match: announced, so foreseeable.</summary>
    LocalEvent,
}
