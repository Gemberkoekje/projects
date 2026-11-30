namespace Kluskat.application.Commands;

/// <summary>
/// Makes sure the owner's account exists, with the configured address. Run at every start, before
/// anything else touches a household. Returns the owner, so it is not an <see cref="ICommand"/>.
/// </summary>
public sealed record EigenaarVastleggen
{
    /// <summary>The owner's address, from config <c>Auth:Eigenaar</c>.</summary>
    public string Email { get; init; } = string.Empty;
}
