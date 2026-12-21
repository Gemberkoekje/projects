namespace Zeef.infrastructure.Adapters.Prowlarr;

/// <summary>What the Prowlarr adapter needs besides its base address, read once in the composition root.</summary>
public sealed record ProwlarrSettings
{
    /// <summary>Prowlarr's API key (<c>PROWLARR__AUTH__APIKEY</c> in the <c>zeef-stack</c> item).</summary>
    public required string ApiKey { get; init; }
}
