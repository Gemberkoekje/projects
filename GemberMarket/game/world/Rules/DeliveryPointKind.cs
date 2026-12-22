namespace GemberMarket.Presentation.World.Rules;

/// <summary>Where a store takes its goods in (docs/QUESTIONS.md, Q71).</summary>
internal enum DeliveryPointKind
{
    None = 0,

    /// <summary>Through the entrance: old-town stores with houses on both sides.</summary>
    FrontDoor,

    /// <summary>Through a door at the back, reached by a yard or an alley. Not built yet.</summary>
    BackDoor,

    /// <summary>At docks on the store's own ground. Not built yet.</summary>
    LoadingArea,
}
