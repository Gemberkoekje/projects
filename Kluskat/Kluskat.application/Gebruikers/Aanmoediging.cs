namespace Kluskat.application.Gebruikers;

/// <summary>
/// A maatje's sticker on one of your done klussen. Shared by all households; one per cheerer and
/// completion, so a tap on another sticker replaces it.
/// </summary>
public sealed record Aanmoediging
{
    /// <summary>The document identity.</summary>
    public Guid Id { get; init; }

    /// <summary>The account that cheered.</summary>
    public Guid Van { get; init; }

    /// <summary>The account whose klus it was.</summary>
    public Guid Voor { get; init; }

    /// <summary>The completion it is about, in <see cref="Voor"/>'s household.</summary>
    public Guid VoltooiingId { get; init; }

    /// <summary>The klus's name when cheered, for the card.</summary>
    public string KlusNaam { get; init; } = string.Empty;

    /// <summary>The sticker.</summary>
    public Sticker Sticker { get; init; }

    /// <summary>When it was (last) given (UTC).</summary>
    public DateTime Op { get; init; }

    /// <summary>Whether the receiver said "Dank je" for it.</summary>
    /// <remarks>
    /// A flag rather than a test on <see cref="GezienOp"/>: Npgsql sends <see cref="DateTime.MinValue"/>
    /// as <c>-infinity</c>, which never equals the <c>0001-01-01</c> stored in the JSON, so a query on
    /// "not seen yet" by date would find nothing.
    /// </remarks>
    public bool Gezien { get; init; }

    /// <summary>When the receiver said "Dank je" (UTC); <see cref="DateTime.MinValue"/> until then.</summary>
    public DateTime GezienOp { get; init; }

    /// <summary>Whether the receiver has not seen it yet.</summary>
    public bool IsNieuw => !Gezien;
}
