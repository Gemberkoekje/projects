namespace Kluskat.application.Gebruikers;

/// <summary>
/// Two accounts that are maatjes: made when someone signs in through the other's invite. Shared by
/// all households. Each side remembers when it last looked at the maatje page, so the klus screen
/// can show a dot when the other did something since.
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

    /// <summary>When <see cref="A"/> last looked at the maatje page (UTC).</summary>
    public DateTime AGezienTot { get; init; }

    /// <summary>When <see cref="B"/> last looked at the maatje page (UTC).</summary>
    public DateTime BGezienTot { get; init; }

    /// <summary>Whether an account is one of the two.</summary>
    /// <param name="gebruiker">The account.</param>
    /// <returns><see langword="true"/> when it is.</returns>
    public bool Met(Guid gebruiker) => A == gebruiker || B == gebruiker;

    /// <summary>The other one of the two.</summary>
    /// <param name="gebruiker">One of the two.</param>
    /// <returns>The other account.</returns>
    public Guid Ander(Guid gebruiker) => A == gebruiker ? B : A;

    /// <summary>When one side last looked at the maatje page.</summary>
    /// <param name="gebruiker">One of the two.</param>
    /// <returns>The moment (UTC); <see cref="DateTime.MinValue"/> when never.</returns>
    public DateTime GezienTot(Guid gebruiker) => A == gebruiker ? AGezienTot : BGezienTot;

    /// <summary>The pair after one side looked at the maatje page.</summary>
    /// <param name="gebruiker">The side that looked.</param>
    /// <param name="nu">When (UTC).</param>
    /// <returns>The updated pair.</returns>
    public Maatschap Gezien(Guid gebruiker, DateTime nu)
        => A == gebruiker ? this with { AGezienTot = nu } : this with { BGezienTot = nu };
}
