namespace Kluskat.application.Commands;

/// <summary>The inviter takes an open invite back: its link stops working.</summary>
public sealed record UitnodigingIntrekken : ICommand
{
    /// <summary>The invite's token.</summary>
    public string Token { get; init; } = string.Empty;
}
