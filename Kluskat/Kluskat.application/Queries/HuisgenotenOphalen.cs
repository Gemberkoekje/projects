using System.Diagnostics.CodeAnalysis;

namespace Kluskat.application.Queries;

/// <summary>The "Huisgenoten" card on the profile.</summary>
[SuppressMessage("Major Code Smell", "S2094:Classes should not be empty", Justification = "A query without fields: the handler takes the account from the current household.")]
public sealed record HuisgenotenOphalen : IQuery<Huisgenotenkaart>;
