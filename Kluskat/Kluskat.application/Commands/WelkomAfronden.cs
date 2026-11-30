namespace Kluskat.application.Commands;

/// <summary>
/// An invited account's first visit: it picks its animal and the name Kluskat calls it by. Returns
/// the account, so it is not an <see cref="ICommand"/>.
/// </summary>
public sealed record WelkomAfronden
{
    /// <summary>The name, as typed.</summary>
    public string Naam { get; init; } = string.Empty;

    /// <summary>The chosen animal.</summary>
    public Dier Dier { get; init; }
}
