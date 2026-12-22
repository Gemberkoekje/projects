namespace GemberMarket.Presentation.World.Rules;

/// <summary>Where a store takes its goods in (docs/QUESTIONS.md, Q71).</summary>
internal enum DeliveryPointKind
{
    None = 0,

    /// <summary>Through the entrance: old-town stores with houses on both sides.</summary>
    FrontDoor,

    /// <summary>Through a roller door in the back wall. The van backs off the street into a loading bay.</summary>
    BackDoor,

    /// <summary>A yard with docks for trucks at the back, and a roller door at the level of the ground for vans.</summary>
    LoadingArea,
}
