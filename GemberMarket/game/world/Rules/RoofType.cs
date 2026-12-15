namespace GemberMarket.Presentation.World.Rules;

/// <summary>A roof shape from the building kit.</summary>
internal enum RoofType
{
    None = 0,

    /// <summary>Ridge running back from the street, hidden behind a decorative front gable (canal houses).</summary>
    FrontGable,

    /// <summary>Ridge running along the street, eaves at front and back (terraces).</summary>
    SideGable,

    /// <summary>A flat roof behind a cornice.</summary>
    Flat,
}
