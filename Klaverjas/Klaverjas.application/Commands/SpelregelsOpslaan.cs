namespace Klaverjas.application.Commands;

/// <summary>Saves the club's rules as Dad typed them (D23).</summary>
public sealed record SpelregelsOpslaan : ICommand
{
    /// <summary>The whole text.</summary>
    public string Tekst { get; init; } = string.Empty;
}
