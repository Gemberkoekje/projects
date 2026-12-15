namespace GemberMarket.Core.Content;

/// <summary>A junction or a segment end, in metres (x east, y south).</summary>
public sealed record MapNode
{
    public required string Id { get; init; }

    public required double X { get; init; }

    public required double Y { get; init; }
}
