namespace Kluskat.application.Commands;

/// <summary>"Stoppen met delen", or "… hoort er niet meer bij": the two stop sharing a list.</summary>
public sealed record DelenStoppen : ICommand
{
    /// <summary>The housemate to stop sharing with.</summary>
    public GebruikerId Huisgenoot { get; init; }
}
