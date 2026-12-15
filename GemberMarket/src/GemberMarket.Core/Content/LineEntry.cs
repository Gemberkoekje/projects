using GemberMarket.Core.Goods;

namespace GemberMarket.Core.Content;

/// <summary>A product line in <c>lines.json</c> (BUILD_BRIEF §6.5). All brands are fictional.</summary>
public sealed record LineEntry
{
    /// <summary>The line's id, such as <c>cola</c>.</summary>
    public required string Id { get; init; }

    /// <summary>Its name in the game.</summary>
    public required string Name { get; init; }

    /// <summary>How it is transported and stored.</summary>
    public required TemperatureClass Temperature { get; init; }

    /// <summary>Cases that fit in one roll cage.</summary>
    public required int CasesPerCage { get; init; }

    /// <summary>What the chain pays per case for depot stock, in euros.</summary>
    public required decimal PurchasePrice { get; init; }

    /// <summary>What a store pays the chain per case, in euros.</summary>
    public required decimal WholesalePrice { get; init; }

    /// <summary>Days from ordering depot stock to its arrival.</summary>
    public required int LeadDays { get; init; }

    /// <summary>Days a case can be sold from the day it reaches the depot; 0 for goods that keep for months.</summary>
    public int ShelfLifeDays { get; init; }
}
