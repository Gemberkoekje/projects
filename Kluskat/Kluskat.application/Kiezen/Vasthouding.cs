namespace Kluskat.application.Kiezen;

/// <summary>
/// A klus held for the housemate who has it on screen, so the other gets a different one (DESIGN.md
/// §10.3). Lives in the list's household, one per klus (the klus id is the identity), and only in a
/// household of more than one: someone alone never writes one.
/// </summary>
public sealed record Vasthouding
{
    /// <summary>How long a hold lasts, unless it ends earlier.</summary>
    public static TimeSpan Duur { get; } = TimeSpan.FromMinutes(30);

    /// <summary>The klus, as the document identity.</summary>
    public Guid Id { get; init; }

    /// <summary>The account it is held for.</summary>
    public Guid Door { get; init; }

    /// <summary>When the hold ends by itself (UTC).</summary>
    public DateTime Tot { get; init; }

    /// <summary>Whether the hold still counts.</summary>
    /// <param name="nu">The current moment (UTC).</param>
    /// <returns><see langword="true"/> until <see cref="Tot"/>.</returns>
    public bool IsGeldig(DateTime nu) => nu < Tot;
}
