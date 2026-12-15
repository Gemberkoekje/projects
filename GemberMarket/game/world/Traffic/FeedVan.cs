namespace GemberMarket.Presentation.World.Traffic;

/// <summary>
/// A feed vehicle as the decorative traffic sees it at one moment: where it is along its path and how it moves.
/// The traffic makes way for it; nothing the traffic does moves it (golden rule 2).
/// </summary>
internal sealed class FeedVan
{
    /// <summary>A feed vehicle on its laid-out path.</summary>
    public FeedVan(FeedRoute route, float length, float width)
    {
        ArgumentNullException.ThrowIfNull(route);
        Route = route;
        Length = length;
        Width = width;
    }

    /// <summary>Its path and schedule.</summary>
    public FeedRoute Route { get; }

    /// <summary>Its length in metres.</summary>
    public float Length { get; }

    /// <summary>Its width in metres.</summary>
    public float Width { get; }

    /// <summary>Whether it is on the street now (between its first and last move).</summary>
    public bool OnStreet { get; set; }

    /// <summary>How far its middle is along its path, in metres.</summary>
    public double Distance { get; set; }

    /// <summary>Its speed in m/s.</summary>
    public float Speed { get; set; }

    /// <summary>Where it will be a little ahead in time, so junctions can be kept clear for it.</summary>
    public double DistanceAhead { get; set; }

    /// <summary>Whether it stands pulled in at the kerb, so traffic may squeeze past.</summary>
    public bool Parked { get; set; }

    /// <summary>Seconds until it next moves (0 while moving).</summary>
    public float DepartsIn { get; set; }

    /// <summary>How far it has pulled in, positive to the right of travel.</summary>
    public float Lateral { get; set; }

    /// <summary>Where along its path its next stop at the kerb is; −1 when it has none left.</summary>
    public double StopAt { get; set; } = -1;

    /// <summary>Seconds until that stop ends.</summary>
    public float StopEndsIn { get; set; }

    /// <summary>How far it will have pulled in at that stop, positive to the right of travel.</summary>
    public float StopLateral { get; set; }
}
