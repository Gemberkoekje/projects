namespace Kluskat.application.Queries;

/// <summary>The current account's maatjes and, for the owner, the open invite.</summary>
public sealed record MaatjesOphalen : IQuery<Maatjesoverzicht>;
