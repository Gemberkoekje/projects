namespace GemberFit.Api.Endpoints;

/// <summary><c>GET /api/exercises</c>: the whole library for Oefeningen, with the user's equipment (PLAN.md D51).</summary>
public static class ExercisesEndpoint
{
    /// <summary>The route, under <c>/api</c>.</summary>
    public const string Route = "/exercises";

    /// <summary>Handles the request.</summary>
    /// <param name="handler">The query handler.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>200 with every exercise.</returns>
    public static async Task<IResult> HandleAsync(GetExercisesHandler handler, CancellationToken cancellationToken)
        => Results.Ok(await handler.HandleAsync(GetExercises.All, cancellationToken));
}
