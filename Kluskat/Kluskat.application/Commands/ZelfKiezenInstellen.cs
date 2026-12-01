namespace Kluskat.application.Commands;

/// <summary>"Laat me kiezen" on the profile: three klussen to pick from, or one at a time.</summary>
public sealed record ZelfKiezenInstellen : ICommand
{
    /// <summary>Whether the klus screen offers a choice.</summary>
    public bool Aan { get; init; }
}
