namespace Kluskat.application.Gebruikers;

/// <summary>
/// Two accounts that are maatjes: made when someone signs in through the other's invite. Shared by
/// all households. Slice 3 builds the maatje page and the cheering on it.
/// </summary>
public sealed record Maatschap
{
    /// <summary>The document identity.</summary>
    public Guid Id { get; init; }

    /// <summary>The account that invited.</summary>
    public Guid A { get; init; }

    /// <summary>The account that joined.</summary>
    public Guid B { get; init; }

    /// <summary>Since when (UTC).</summary>
    public DateTime Sinds { get; init; }

    /// <summary>Whether an account is one of the two.</summary>
    /// <param name="gebruiker">The account.</param>
    /// <returns><see langword="true"/> when it is.</returns>
    public bool Met(Guid gebruiker) => A == gebruiker || B == gebruiker;

    /// <summary>The other one of the two.</summary>
    /// <param name="gebruiker">One of the two.</param>
    /// <returns>The other account.</returns>
    public Guid Ander(Guid gebruiker) => A == gebruiker ? B : A;
}
