namespace Kluskat.application.Commands;

/// <summary>An account that is already signed in opens someone's link and becomes their maatje.</summary>
public sealed record UitnodigingAannemen : ICommand
{
    /// <summary>The invite's token.</summary>
    public string Token { get; init; } = string.Empty;
}
