using CharacterCreator.core.Rules;

namespace CharacterCreator.application.Void;

/// <summary>VOID's skills at one moment, as <c>GET /skills</c> gives them (DESIGN.md §3.1).</summary>
/// <remarks>Immutable and thread-safe.</remarks>
public sealed record VoidSnapshot
{
    /// <summary>Where it came from: the VOID address, or the offline snapshot's description.</summary>
    public required string Source { get; init; }

    /// <summary>When it was taken.</summary>
    public required DateTimeOffset TakenAt { get; init; }

    /// <summary>Whether it is the synthesized offline snapshot rather than a VOID's answer.</summary>
    public required bool Synthesized { get; init; }

    /// <summary>Every skill VOID has, including the SL-only and deprecated ones.</summary>
    public required IReadOnlyList<VoidSkill> Skills { get; init; }

    /// <summary>
    /// The rules for a new character: the XP it starts with and how much may be left over. VOID
    /// gives them beside its skills (void <c>feature/skills-requirements-api</c>); a VOID without
    /// them leaves the Character Creator's own (<see cref="CreationRules.Vortex"/>).
    /// </summary>
    public CreationRules Creation { get; init; } = CreationRules.Vortex;

    /// <summary>Whether <see cref="Creation"/> came from VOID rather than the Character Creator's own numbers.</summary>
    public bool CreationFromVoid { get; init; }
}

/// <summary>One skill as VOID knows it.</summary>
/// <remarks>Immutable and thread-safe.</remarks>
public sealed record VoidSkill
{
    /// <summary>VOID's id; differs between VOID instances.</summary>
    public required int Id { get; init; }

    /// <summary>VOID's name, such as <c>healer A (elemental)</c>.</summary>
    public required string Name { get; init; }

    /// <summary>XP per purchase.</summary>
    public required int Cost { get; init; }

    /// <summary>Purchases allowed at creation; 0 for an extra skill.</summary>
    public required int BaseMax { get; init; }

    /// <summary>Purchases allowed in total.</summary>
    public required int TimesMax { get; init; }

    /// <summary>Whether VOID has retired it.</summary>
    public required bool Deprecated { get; init; }

    /// <summary>The energy type it gives per day; empty for none.</summary>
    public required string Manatype { get; init; }

    /// <summary>How much energy per purchase.</summary>
    public required int ManaAmount { get; init; }

    /// <summary>The imbue type its cap is for; empty for none.</summary>
    public required string ImbueType { get; init; }

    /// <summary>The imbue cap per purchase.</summary>
    public required int ImbueCap { get; init; }

    /// <summary>Whether it has a loresheet.</summary>
    public required bool Loresheet { get; init; }

    /// <summary>Its prerequisite groups (DESIGN.md §3.2).</summary>
    public required IReadOnlyList<VoidRequirement> Requirements { get; init; }
}

/// <summary>One prerequisite group as VOID stores it: kind, amount, and skills by VOID id.</summary>
/// <remarks>Immutable and thread-safe.</remarks>
public sealed record VoidRequirement
{
    /// <summary><c>any</c>, <c>points</c> or <c>extra</c>.</summary>
    public required string Kind { get; init; }

    /// <summary>Times, XP or extra skills.</summary>
    public required int Amount { get; init; }

    /// <summary>The skills, by VOID id; none for <c>extra</c>.</summary>
    public required IReadOnlyList<int> Skills { get; init; }
}
