namespace GemberFit.Api.Endpoints;

/// <summary><c>PUT /api/profile</c>: what Instellingen knows about the user (PLAN.md D30).</summary>
public static class ProfileEndpoint
{
    /// <summary>The route, under <c>/api</c>.</summary>
    public const string Route = "/profile";

    /// <summary>Handles the request.</summary>
    /// <param name="request">The profile.</param>
    /// <param name="handler">The command handler.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>200 with the stored profile, or 400 with what is out of range.</returns>
    public static async Task<IResult> HandleAsync(SaveProfile request, SaveProfileHandler handler, CancellationToken cancellationToken)
    {
        var saved = await handler.HandleAsync(request, cancellationToken);
        return saved.IsValid
            ? Results.Ok(saved.Value)
            : Problems.From(saved.Messages);
    }
}
