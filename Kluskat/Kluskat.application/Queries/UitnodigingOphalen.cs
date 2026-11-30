namespace Kluskat.application.Queries;

/// <summary>The invite behind a link, for the invite page. Asked before anyone is signed in.</summary>
public sealed record UitnodigingOphalen : IQuery<UitnodigingOverzicht>
{
    /// <summary>The token from the link.</summary>
    public string Token { get; init; } = string.Empty;
}
