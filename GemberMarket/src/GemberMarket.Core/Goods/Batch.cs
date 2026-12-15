namespace GemberMarket.Core.Goods;

/// <summary>
/// Cases of one line that arrived together and share a date. Stock is sold and loaded oldest first: by expiry, then by
/// arrival, then by the order the batches were made in.
/// </summary>
internal sealed class Batch
{
    public Batch(int cases, int expiry, BatchKind kind, int arrived, long order)
    {
        Cases = cases;
        Expiry = expiry;
        Kind = kind;
        Arrived = arrived;
        Order = order;
    }

    public int Cases { get; set; }

    /// <summary>The last game day (from 0) it may be sold on; <see cref="int.MaxValue"/> for ambient goods.</summary>
    public int Expiry { get; }

    public BatchKind Kind { get; }

    /// <summary>Game seconds it reached where it is.</summary>
    public int Arrived { get; }

    public long Order { get; }

    /// <summary>Whether the store has paid for it.</summary>
    public bool Paid => Kind == BatchKind.Ordered;

    /// <summary>Puts a batch into a list kept oldest first.</summary>
    public static void Insert(List<Batch> batches, Batch batch)
    {
        var at = batches.Count;
        while (at > 0 && Compare(batches[at - 1], batch) > 0)
        {
            at--;
        }

        batches.Insert(at, batch);
    }

    /// <summary>The cases in a list.</summary>
    public static int Total(List<Batch> batches)
    {
        var total = 0;
        foreach (var batch in batches)
        {
            total += batch.Cases;
        }

        return total;
    }

    private static int Compare(Batch a, Batch b)
    {
        var byExpiry = a.Expiry.CompareTo(b.Expiry);
        if (byExpiry != 0)
        {
            return byExpiry;
        }

        var byArrival = a.Arrived.CompareTo(b.Arrived);
        return byArrival != 0 ? byArrival : a.Order.CompareTo(b.Order);
    }
}
