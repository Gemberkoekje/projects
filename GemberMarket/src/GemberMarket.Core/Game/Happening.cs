namespace GemberMarket.Core.Game;

/// <summary>A scheduled happening: its kind and up to two arguments, such as a trip's index or a line and a number of cases.</summary>
internal readonly record struct Happening(HappeningKind Kind, int A, int B);
