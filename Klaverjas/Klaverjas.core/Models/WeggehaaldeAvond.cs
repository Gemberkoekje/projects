namespace Klaverjas.core.Models;

/// <summary>
/// An evening Dad took out with "Deze avond weghalen" (D21). It counts nowhere, but keeps its results,
/// so "Terugzetten" can bring it back. One document per date.
/// </summary>
public sealed record WeggehaaldeAvond
{
    /// <summary>The document identity: the date as <c>yyyy-MM-dd</c>.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>The evening.</summary>
    public DateOnly Datum { get; init; }

    /// <summary>When it was taken out (UTC).</summary>
    public DateTime WeggehaaldOp { get; init; }

    /// <summary>The results as they were.</summary>
    public IReadOnlyList<Uitslag> Uitslagen { get; init; } = [];

    /// <summary>An evening as it is taken out.</summary>
    /// <param name="avond">The evening.</param>
    /// <param name="weggehaaldOp">When (UTC).</param>
    /// <returns>The evening with its results, to keep.</returns>
    public static WeggehaaldeAvond Van(Avond avond, DateTime weggehaaldOp)
    {
        ArgumentNullException.ThrowIfNull(avond);

        return new WeggehaaldeAvond { Id = avond.Id, Datum = avond.Datum, WeggehaaldOp = weggehaaldOp, Uitslagen = avond.Uitslagen };
    }
}
