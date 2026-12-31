namespace Klaverjas.core.Models;

/// <summary>One of the club's rules, as the players' page shows it (D23).</summary>
public sealed record Spelregel
{
    /// <summary>The rule's number as Dad typed it; empty for text above the first rule.</summary>
    public string Nummer { get; init; } = string.Empty;

    /// <summary>The heading ("Roem"); empty for a rule that is only text.</summary>
    public string Kop { get; init; } = string.Empty;

    /// <summary>What is under it, in order.</summary>
    public IReadOnlyList<SpelregelDeel> Delen { get; init; } = [];
}

/// <summary>A piece of a rule: a paragraph, a point of a list, or a small table.</summary>
public sealed record SpelregelDeel
{
    /// <summary>The point's mark ("a." or "•"); empty for a paragraph or a table.</summary>
    public string Teken { get; init; } = string.Empty;

    /// <summary>The text; empty for a table.</summary>
    public string Tekst { get; init; } = string.Empty;

    /// <summary>The table's rows; empty for text.</summary>
    public IReadOnlyList<SpelregelWaarde> Waarden { get; init; } = [];
}

/// <summary>A row of a rule's table: "Troefboer" is worth "20 punten".</summary>
public sealed record SpelregelWaarde
{
    /// <summary>What it is.</summary>
    public string Naam { get; init; } = string.Empty;

    /// <summary>What it is worth.</summary>
    public string Waarde { get; init; } = string.Empty;
}
