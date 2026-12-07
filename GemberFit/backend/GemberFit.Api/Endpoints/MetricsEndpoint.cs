using System.Globalization;
using Microsoft.AspNetCore.Mvc;

namespace GemberFit.Api.Endpoints;

/// <summary>
/// <c>GET /api/metrics?from=yyyy-MM-dd&amp;to=yyyy-MM-dd</c>: the model's days (PLAN.md D32). Either
/// end may be left out; without both, every day comes back.
/// </summary>
public static class MetricsEndpoint
{
    /// <summary>The route, under <c>/api</c>.</summary>
    public const string Route = "/metrics";

    /// <summary>Handles the request.</summary>
    /// <param name="handler">The query handler.</param>
    /// <param name="from">The first day, <c>yyyy-MM-dd</c>; empty for the first there is.</param>
    /// <param name="to">The last day, <c>yyyy-MM-dd</c>; empty for the last there is.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>200 with the days, or 400 for a date that can't be read or a range that ends before it starts.</returns>
    public static async Task<IResult> HandleAsync(
        GetMetricsHandler handler,
        [FromQuery] string from = "",
        [FromQuery] string to = "",
        CancellationToken cancellationToken = default)
    {
        var messages = new List<IValidationMessage>();
        var first = Parse(from, DateOnly.MinValue, nameof(from), messages);
        var last = Parse(to, DateOnly.MaxValue, nameof(to), messages);
        if (messages.Count > 0)
        {
            return Problems.From(messages);
        }

        var page = await handler.HandleAsync(new GetMetrics { From = first, To = last }, cancellationToken);
        return page.IsValid
            ? Results.Ok(page.Value)
            : Problems.From(page.Messages);
    }

    private static DateOnly Parse(string text, DateOnly fallback, string name, List<IValidationMessage> messages)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return fallback;
        }

        if (DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        {
            return date;
        }

        messages.Add(ValidationMessage.Error($"'{text}' is not a date like 2026-12-05.", name));
        return fallback;
    }
}
