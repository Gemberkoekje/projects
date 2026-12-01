namespace Kluskat.application.Commands;

/// <summary>"Was al gedaan" on the klus screen: the klus was done without the app, lately enough to count.</summary>
public sealed record KlusAlGedaan : ICommand
{
    /// <summary>The klus that was already done.</summary>
    public KlusId KlusId { get; init; }
}
