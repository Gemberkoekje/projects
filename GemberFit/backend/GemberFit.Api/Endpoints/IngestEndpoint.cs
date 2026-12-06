using GemberFit.Api.Contracts;

namespace GemberFit.Api.Endpoints;

/// <summary><c>POST /api/ingest</c>: stores an upload; a 200 tells the phone to keep its new change token.</summary>
public static class IngestEndpoint
{
    /// <summary>The route, under <c>/api</c>.</summary>
    public const string Route = "/ingest";

    /// <summary>Handles the request.</summary>
    /// <param name="request">The upload.</param>
    /// <param name="handler">The command handler.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>200 with the receipt, or 400 with what is wrong.</returns>
    public static async Task<IResult> HandleAsync(IngestRequest request, IngestBatchHandler handler, CancellationToken cancellationToken)
    {
        var receipt = await handler.HandleAsync(request.ToCommand(), cancellationToken);
        return receipt.IsValid
            ? Results.Ok(receipt.Value)
            : Problems.From(receipt.Messages);
    }
}
