namespace Kluskat.application.ReadModels;

/// <summary>The maatjes button on the klus screen: who, and whether they did something since you last looked.</summary>
public sealed record Maatjesbalk
{
    /// <summary>The maatjes, longest first; empty when there are none.</summary>
    public IReadOnlyList<Maatje> Maatjes { get; init; } = [];

    /// <summary>Whether a maatje did a klus after you last opened the maatje page.</summary>
    public bool IetsNieuws { get; init; }
}
