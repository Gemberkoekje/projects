using GemberMarket.Core.Content;

namespace GemberMarket.Core.Stores;

/// <summary>A store during a scenario.</summary>
internal sealed class StoreState
{
    public StoreState(int index, StoreEntry entry, int node, string name, OwnerState owner, StoreLineState[] lines, double profileTotal)
    {
        Index = index;
        Entry = entry;
        Node = node;
        Name = name;
        Owner = owner;
        Lines = lines;
        ProfileTotal = profileTotal;
    }

    /// <summary>The store's index in <c>stores.json</c>, which keys its demand draws.</summary>
    public int Index { get; }

    public StoreEntry Entry { get; }

    /// <summary>The map node where vans stop.</summary>
    public int Node { get; }

    /// <summary>The site's name.</summary>
    public string Name { get; }

    public OwnerState Owner { get; }

    /// <summary>One per scenario line, in the scenario's order.</summary>
    public StoreLineState[] Lines { get; }

    /// <summary>The day profile's integral over the opening hours, which block shares are divided by.</summary>
    public double ProfileTotal { get; }

    /// <summary>The cases of one temperature class in the store.</summary>
    public int StockOf(Goods.TemperatureClass temperature)
    {
        var total = 0;
        foreach (var line in Lines)
        {
            if (line.Line.Temperature == temperature)
            {
                total += line.Stock;
            }
        }

        return total;
    }

    public int RoomOf(Goods.TemperatureClass temperature) =>
        temperature == Goods.TemperatureClass.Chilled ? Entry.Room.Chilled : Entry.Room.Ambient;
}
