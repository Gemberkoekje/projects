using GemberFit.Api.Contracts;

namespace GemberFit.Api.Endpoints;

/// <summary>
/// <c>POST /api/events</c>: stores session logs and "Ik voel me weer goed" (PLAN.md D43), then makes
/// today's plan again. A 200 tells the phone to drop the events from its queue.
/// </summary>
public static class EventsEndpoint
{
    /// <summary>The route, under <c>/api</c>.</summary>
    public const string Route = "/events";

    /// <summary>Handles the request.</summary>
    /// <param name="request">The events.</param>
    /// <param name="handler">The command handler.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>200 with the receipt, or 400 with what is wrong.</returns>
    public static async Task<IResult> HandleAsync(EventsRequest request, SaveEventsHandler handler, CancellationToken cancellationToken)
    {
        var receipt = await handler.HandleAsync(request.ToCommand(), cancellationToken);
        return receipt.IsValid
            ? Results.Ok(receipt.Value)
            : Problems.From(receipt.Messages);
    }
}
