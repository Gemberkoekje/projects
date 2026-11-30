namespace Kluskat.application.Commands;

/// <summary>A tap on a sticker under one of a maatje's done klussen.</summary>
public sealed record Aanmoedigen : ICommand
{
    /// <summary>The maatje's account.</summary>
    public Guid Maatje { get; init; }

    /// <summary>The maatje's completion.</summary>
    public Guid Voltooiing { get; init; }

    /// <summary>The sticker.</summary>
    public Sticker Sticker { get; init; }
}
