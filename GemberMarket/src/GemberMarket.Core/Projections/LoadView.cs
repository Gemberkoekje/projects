namespace GemberMarket.Core.Projections;

/// <summary>The cases of one line planned for a stop.</summary>
/// <param name="Line">The line's id.</param>
/// <param name="LineName">The line's name.</param>
/// <param name="Cases">The cases.</param>
public sealed record LoadView(string Line, string LineName, int Cases);
