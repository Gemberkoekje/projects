using Kluskat.application.Ports;
using Microsoft.Extensions.DependencyInjection;

namespace Kluskat.WebApp;

/// <summary>
/// Chooses the household of a request: the signed-in account's own documents, and the list it uses
/// (its own, or a housemate's). Which list is read from the account on every request, not from the
/// cookie, so a housemate who is seen off loses the shared list at once.
/// </summary>
public static class HuishoudenKeuze
{
    /// <summary>Middleware that chooses the household before the page runs.</summary>
    /// <param name="context">The request.</param>
    /// <param name="next">The rest of the pipeline.</param>
    /// <returns>A task that completes with the request.</returns>
    public static Task KiezenAsync(HttpContext context, RequestDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);

        return KiezenEnVerderAsync(context, next);
    }

    private static async Task KiezenEnVerderAsync(HttpContext context, RequestDelegate next)
    {
        if (Aanmelding.TryGebruiker(context.User, out var gebruiker))
        {
            var account = await context.RequestServices.GetRequiredService<IGebruikerStore>().LadenAsync(gebruiker, context.RequestAborted);
            var lijst = account.IsValid ? account.Value.Lijst : gebruiker;
            context.RequestServices.GetRequiredService<HuidigHuishouden>().Kiezen(gebruiker, lijst);
        }

        await next(context);
    }
}
