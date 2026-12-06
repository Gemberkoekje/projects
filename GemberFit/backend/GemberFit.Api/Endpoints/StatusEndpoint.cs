namespace GemberFit.Api.Endpoints;

/// <summary><c>GET /api/status</c>: per kind of data, how much the backend has and up to when.</summary>
public static class StatusEndpoint
{
    /// <summary>The route, under <c>/api</c>.</summary>
    public const string Route = "/status";

    /// <summary>Handles the request.</summary>
    /// <param name="handler">The query handler.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>200 with the status.</returns>
    public static async Task<IResult> HandleAsync(GetSyncStatusHandler handler, CancellationToken cancellationToken)
        => Results.Ok(await handler.HandleAsync(new GetSyncStatus(), cancellationToken));
}
