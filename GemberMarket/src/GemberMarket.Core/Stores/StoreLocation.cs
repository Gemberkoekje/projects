namespace GemberMarket.Core.Stores;

/// <summary>Where a store is (GDD Stores and franchise owners); it sets access rules and traffic exposure through the map.</summary>
public enum StoreLocation
{
    /// <summary>Not set.</summary>
    None = 0,

    /// <summary>In the restricted old town.</summary>
    CityCentre,

    /// <summary>In a residential part of town.</summary>
    Suburb,

    /// <summary>In a village outside town.</summary>
    Village,

    /// <summary>A large store outside town or at the mall.</summary>
    OutOfTown,
}
