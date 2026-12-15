namespace GemberMarket.Core.Review;

/// <summary>How one line sold in one store today.</summary>
/// <param name="Store">The store's id.</param>
/// <param name="Line">The line's id.</param>
/// <param name="Sold">Cases sold.</param>
/// <param name="Lost">Cases customers wanted while the shelf was empty.</param>
/// <param name="EmptySeconds">Opening time the shelf was empty.</param>
public sealed record ShelfLine(string Store, string Line, int Sold, int Lost, int EmptySeconds);
