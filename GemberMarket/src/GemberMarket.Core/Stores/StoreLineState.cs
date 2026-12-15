using GemberMarket.Core.Content;
using GemberMarket.Core.Goods;

namespace GemberMarket.Core.Stores;

/// <summary>One line in one store during a scenario: its batches, the owner's orders and how today went.</summary>
internal sealed class StoreLineState
{
    public StoreLineState(int index, LineEntry line, double casesPerDay)
    {
        Index = index;
        Line = line;
        CasesPerDay = casesPerDay;
    }

    /// <summary>The line's index among the scenario's lines.</summary>
    public int Index { get; }

    public LineEntry Line { get; }

    /// <summary>Base demand before the weekday, the time of day, events and noise.</summary>
    public double CasesPerDay { get; }

    /// <summary>Stock, oldest first.</summary>
    public List<Batch> Batches { get; } = [];

    public int Stock => Batch.Total(Batches);

    /// <summary>The order for today and the cases delivered against it so far, early ones from yesterday included.</summary>
    public int OrderToday { get; set; }

    public int CoveredToday { get; set; }

    /// <summary>Tomorrow's order, known at today's plan time, and what was brought early against it.</summary>
    public int OrderTomorrow { get; set; }

    public int CoveredTomorrow { get; set; }

    /// <summary>Today's order still to come.</summary>
    public int DueToday => Math.Max(0, OrderToday - CoveredToday);

    public int DueTomorrow => Math.Max(0, OrderTomorrow - CoveredTomorrow);

    /// <summary>Game seconds the shelf ran empty, or −1 while it has stock.</summary>
    public int EmptySince { get; set; } = -1;

    /// <summary>The cause of the current empty spell, or −1.</summary>
    public int EmptyCause { get; set; } = -1;

    /// <summary>Sales lost in the current empty spell.</summary>
    public int LostInSpell { get; set; }

    public int EmptySecondsToday { get; set; }

    public int SoldToday { get; set; }

    public int LostToday { get; set; }

    /// <summary>The cause of today's first refusal of goods for the order, or −1.</summary>
    public int RefusalCause { get; set; } = -1;

    /// <summary>The cause of goods for this store left at the depot today, or −1.</summary>
    public int DepotShortCause { get; set; } = -1;

    /// <summary>Yesterday's short delivery, an intermediate cause, or −1.</summary>
    public int ShortYesterday { get; set; } = -1;
}
