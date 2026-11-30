namespace Kluskat.application.Commands;

/// <summary>
/// A tap on the "Je dier" card: another animal, or another coat. Returns the account, so it is not an
/// <see cref="ICommand"/>.
/// </summary>
public sealed record UiterlijkKiezen
{
    /// <summary>The animal; <see cref="Dier.None"/> keeps the current one.</summary>
    public Dier Dier { get; init; }

    /// <summary>The coat; <see cref="Vacht.None"/> keeps the current one if the animal has it, else takes its default.</summary>
    public Vacht Vacht { get; init; }
}
