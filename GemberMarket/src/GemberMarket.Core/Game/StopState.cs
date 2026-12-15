namespace GemberMarket.Core.Game;

/// <summary>What became of a stop.</summary>
public enum StopState
{
    /// <summary>No state.</summary>
    None = 0,

    /// <summary>Not reached yet.</summary>
    Pending,

    /// <summary>The store took the goods (some lines may have been refused).</summary>
    Delivered,

    /// <summary>The store refused the whole delivery (after its last slot, or with nobody to receive it).</summary>
    Refused,
}
