namespace GemberMarket.Core.Routing;

/// <summary>Something that happened on a drive, with the note or bulletin the feed shows for it.</summary>
/// <param name="Time">Game seconds.</param>
/// <param name="Kind">What happened.</param>
/// <param name="Segment">The segment it concerns, or −1.</param>
/// <param name="IncidentId">The incident it concerns, or empty.</param>
/// <param name="Text">The driver's note or the bulletin heard.</param>
public readonly record struct DriveEvent(int Time, DriveEventKind Kind, int Segment, string IncidentId, string Text);
