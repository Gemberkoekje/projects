namespace Klaverjas.application.Commands;

/// <summary>"Terugzetten" next to a removed evening (D21).</summary>
public sealed record AvondTerugzetten : ICommand
{
    /// <summary>The evening.</summary>
    public DateOnly Datum { get; init; }
}
