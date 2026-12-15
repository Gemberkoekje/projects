using GemberMarket.Core.Events;

namespace GemberMarket.Core.Commands;

/// <summary>What a command did: the events it caused, or every reason it was refused.</summary>
public sealed record CommandResult
{
    /// <summary>True when the command was carried out.</summary>
    public bool Accepted => Rejections.Count == 0;

    /// <summary>The events it caused, in order.</summary>
    public IReadOnlyList<GameEvent> Events { get; init; } = [];

    /// <summary>Why it was refused; empty when accepted.</summary>
    public IReadOnlyList<Rejection> Rejections { get; init; } = [];
}
