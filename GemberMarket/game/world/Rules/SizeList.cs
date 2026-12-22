namespace GemberMarket.Presentation.World.Rules;

/// <summary>The sizes of place the world can show, world/sizes.json, smallest first.</summary>
internal sealed record SizeList
{
    /// <summary>True for content Claude Code wrote, until the designer replaces it.</summary>
    public bool Placeholder { get; init; }

    /// <summary>The id of the size that opens when none is asked for.</summary>
    public required string Default { get; init; }

    /// <summary>The sizes, in the order the demo offers them.</summary>
    public required IReadOnlyList<SizeRule> Sizes { get; init; }

    /// <summary>The size with an id, or the default one for an empty id.</summary>
    /// <param name="id">The id, or empty.</param>
    /// <returns>The size.</returns>
    /// <exception cref="InvalidDataException">There is no such size.</exception>
    public SizeRule Find(string id)
    {
        var wanted = id.Length == 0 ? Default : id;
        return Sizes.FirstOrDefault(s => s.Id == wanted)
            ?? throw new InvalidDataException($"There is no size '{wanted}'; world/sizes.json has {string.Join(", ", Sizes.Select(s => s.Id))}.");
    }
}
