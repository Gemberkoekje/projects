using System.Text.Json.Serialization;
using CharacterCreator.core.Skills;

namespace CharacterCreator.core.Content;

/// <summary>
/// What the Character Creator adds to a VOID skill: names, text, page, spells, recipes and loresheet
/// (DESIGN.md §4.1). One entry per skill the picker offers, which is one per VOID skill.
/// </summary>
/// <remarks>Immutable and thread-safe.</remarks>
public sealed record SkillContent
{
    /// <summary>The skill's key: a slug of its VOID name, such as <c>healer-a-elemental</c>.</summary>
    public required SkillKey Key { get; init; }

    /// <summary>The VOID skill this entry stands for, by VOID's name, such as <c>healer A (elemental)</c>.</summary>
    public required string Void { get; init; }

    /// <summary>The book's names for it; more than one where VOID files two book skills under one.</summary>
    public required IReadOnlyList<string> Book { get; init; }

    /// <summary>The name to show.</summary>
    public required LocalizedText Name { get; init; }

    /// <summary>The picker's group, such as <c>Pantservaardigheden</c>.</summary>
    public required LocalizedText Category { get; init; }

    /// <summary>The page of the skills book its heading is on.</summary>
    public required int Page { get; init; }

    /// <summary>Which book <see cref="Page"/> is from, such as <c>2026-v07</c>.</summary>
    public required string PageFrom { get; init; }

    /// <summary>
    /// The cost the book prints, for the VOID import to compare with VOID's cost; -1 when not found.
    /// VOID's cost is the one the rules use (DESIGN.md §2, decision 3).
    /// </summary>
    public required int BookCost { get; init; }

    /// <summary>What the skill does.</summary>
    public required LocalizedText Description { get; init; }

    /// <summary>Properties VOID does not hold, such as hit points (DESIGN.md §3.1).</summary>
    public required IReadOnlyList<SkillProperty> Properties { get; init; }

    /// <summary>The spells or techniques the skill gives.</summary>
    public required IReadOnlyList<SpellContent> Spells { get; init; }

    /// <summary>The recipes the skill gives.</summary>
    public required IReadOnlyList<RecipeContent> Recipes { get; init; }

    /// <summary>The loresheet, if there is one.</summary>
    public required Loresheet Loresheet { get; init; }
}

/// <summary>A property of a skill that VOID does not hold, such as <c>hitpoints</c> or <c>inspiration</c>.</summary>
/// <remarks>Immutable and thread-safe.</remarks>
public sealed record SkillProperty
{
    /// <summary>The property, as Thorfgin named it: <c>hitpoints</c>, <c>armourpoints</c>, <c>elemental_mana</c>, ….</summary>
    public required string Name { get; init; }

    /// <summary>What one purchase gives.</summary>
    public required int Value { get; init; }
}

/// <summary>A loresheet: a PDF on the-vortex.nl, and sometimes a font that goes with it.</summary>
/// <remarks>Immutable and thread-safe.</remarks>
public sealed record Loresheet
{
    /// <summary>No loresheet.</summary>
    public static Loresheet None { get; } = new() { Url = string.Empty, Page = 0, Extra = string.Empty };

    /// <summary>The PDF's address; empty when there is no loresheet.</summary>
    public required string Url { get; init; }

    /// <summary>The page in the PDF.</summary>
    public required int Page { get; init; }

    /// <summary>A second file, such as the runes font; empty when there is none.</summary>
    public required string Extra { get; init; }

    /// <summary>Whether there is a loresheet.</summary>
    [JsonIgnore]
    public bool Exists => !string.IsNullOrEmpty(Url);
}

/// <summary>A spell or fighter technique.</summary>
/// <remarks>Immutable and thread-safe.</remarks>
public sealed record SpellContent
{
    /// <summary>Thorfgin's id, unique within the content.</summary>
    public required int Id { get; init; }

    /// <summary>The spell's name.</summary>
    public required LocalizedText Name { get; init; }

    /// <summary>The energy it costs, such as Wilskracht or Mana.</summary>
    public required LocalizedText EnergyType { get; init; }

    /// <summary>How much energy, as the book writes it.</summary>
    public required string Cost { get; init; }

    /// <summary>What is called out.</summary>
    public required LocalizedText Incantation { get; init; }

    /// <summary>What it does.</summary>
    public required LocalizedText Description { get; init; }

    /// <summary>Its reach: direct, touch, self, ….</summary>
    public required LocalizedText Effect { get; init; }

    /// <summary>How long it lasts.</summary>
    public required LocalizedText Duration { get; init; }

    /// <summary>The page of the spells book it is on.</summary>
    public required int Page { get; init; }
}

/// <summary>A crafting or alchemy recipe.</summary>
/// <remarks>Immutable and thread-safe.</remarks>
public sealed record RecipeContent
{
    /// <summary>Thorfgin's id.</summary>
    public required int Id { get; init; }

    /// <summary>The recipe's name.</summary>
    public required LocalizedText Name { get; init; }

    /// <summary>What it makes or does.</summary>
    public required LocalizedText Effect { get; init; }

    /// <summary>The inspiration it costs, as the book writes it.</summary>
    public required string Inspiration { get; init; }

    /// <summary>The components it needs.</summary>
    public required LocalizedText Components { get; init; }
}

/// <summary>Recipes open to everyone in a crafting category, not tied to one skill.</summary>
/// <remarks>Immutable and thread-safe.</remarks>
public sealed record RecipeGroup
{
    /// <summary>The category, such as <c>Ambachtsvaardigheden</c>.</summary>
    public required LocalizedText Category { get; init; }

    /// <summary>The recipes.</summary>
    public required IReadOnlyList<RecipeContent> Recipes { get; init; }
}

/// <summary>An archetype to start from, such as a light fighter (DESIGN.md §5, Voorbeelden).</summary>
/// <remarks>Immutable and thread-safe.</remarks>
public sealed record PresetContent
{
    /// <summary>The preset's key.</summary>
    public required string Key { get; init; }

    /// <summary>The preset's name.</summary>
    public required LocalizedText Name { get; init; }

    /// <summary>What kind of character it is, and why these skills.</summary>
    public required LocalizedText Information { get; init; }

    /// <summary>The XP it is built for.</summary>
    public required decimal Xp { get; init; }

    /// <summary>Whether it is a new character (15 XP, creation rules).</summary>
    public required bool NewCharacter { get; init; }

    /// <summary>Its skills.</summary>
    public required IReadOnlyList<PresetSkill> Skills { get; init; }
}

/// <summary>A skill in a preset.</summary>
/// <remarks>Immutable and thread-safe.</remarks>
public sealed record PresetSkill
{
    /// <summary>The skill.</summary>
    public required SkillKey Key { get; init; }

    /// <summary>How often it is bought.</summary>
    public required int Times { get; init; }
}

/// <summary>
/// One of Thorfgin's skills (ruleset 2023-10b) and the entry it became, for importing his saves
/// (DESIGN.md §4.3): 2023-10b saves name skills by id, older ones by name.
/// </summary>
/// <remarks>Immutable and thread-safe.</remarks>
public sealed record LegacySkill
{
    /// <summary>Thorfgin's id.</summary>
    public required int Id { get; init; }

    /// <summary>Thorfgin's Dutch name.</summary>
    public required string Name { get; init; }

    /// <summary>The entry it became.</summary>
    public required SkillKey Key { get; init; }
}
