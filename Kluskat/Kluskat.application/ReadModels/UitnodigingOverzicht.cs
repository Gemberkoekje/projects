namespace Kluskat.application.ReadModels;

/// <summary>What the invite page needs: where the invite stands and who sent it.</summary>
public sealed record UitnodigingOverzicht
{
    /// <summary>The token.</summary>
    public string Token { get; init; } = string.Empty;

    /// <summary>Where it stands; <see cref="UitnodigingStatus.None"/> for an unknown token.</summary>
    public UitnodigingStatus Status { get; init; }

    /// <summary>The inviter's account.</summary>
    public Guid Van { get; init; }

    /// <summary>The inviter's name; empty when unknown.</summary>
    public string VanNaam { get; init; } = string.Empty;

    /// <summary>The inviter's animal.</summary>
    public Dier VanDier { get; init; }

    /// <summary>Its coat.</summary>
    public Vacht VanVacht { get; init; }

    /// <summary>
    /// Whether the link only works for an account Kluskat already knows: it was not made by the
    /// owner, so it makes maatjes but no new account.
    /// </summary>
    public bool AlleenVoorBestaand { get; init; }

    /// <summary>Whether the link asks to share the inviter's list (DESIGN.md §10); it then only works for an existing account.</summary>
    public bool Huisgenoot { get; init; }
}
