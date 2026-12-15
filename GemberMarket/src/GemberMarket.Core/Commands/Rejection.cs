namespace GemberMarket.Core.Commands;

/// <summary>Why a command was refused, as a plain message to show beside the thing it concerns (BUILD_BRIEF §5.1).</summary>
/// <param name="Reason">The typed reason.</param>
/// <param name="Text">The message, from <c>content/text/rejections.json</c>.</param>
public sealed record Rejection(RejectReason Reason, string Text);
