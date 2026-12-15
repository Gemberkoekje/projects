namespace GemberMarket.Core.Traffic;

/// <summary>One item of a radio bulletin: an incident that started, cleared or is going on, or a jam on a road.</summary>
/// <param name="Kind">What the item reports.</param>
/// <param name="Incident">The incident's index in the traffic model; −1 for a jam.</param>
/// <param name="Road">The road's name.</param>
/// <param name="Segments">For a jam, the jammed segments; empty otherwise.</param>
public readonly record struct RadioItem(RadioItemKind Kind, int Incident, string Road, IReadOnlyList<int> Segments);
