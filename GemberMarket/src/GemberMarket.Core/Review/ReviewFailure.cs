using GemberMarket.Core.Events;

namespace GemberMarket.Core.Review;

/// <summary>A failure in the day's review, with its message and its cause chain (BUILD_BRIEF §6.12).</summary>
/// <param name="Event">The failure event.</param>
/// <param name="Text">The message, from <c>content/text/events.json</c>.</param>
/// <param name="Chain">Its causes, root causes last.</param>
public sealed record ReviewFailure(GameEvent Event, string Text, IReadOnlyList<CauseStep> Chain);
