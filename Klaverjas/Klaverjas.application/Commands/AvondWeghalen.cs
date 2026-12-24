namespace Klaverjas.application.Commands;

/// <summary>"Ja, deze avond weghalen" (D21).</summary>
public sealed record AvondWeghalen : ICommand
{
    /// <summary>The evening.</summary>
    public DateOnly Datum { get; init; }
}
