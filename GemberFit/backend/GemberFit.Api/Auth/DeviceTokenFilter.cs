namespace GemberFit.Api.Auth;

/// <summary>Lets a request through only with <c>Authorization: Bearer &lt;device token&gt;</c>.</summary>
public sealed class DeviceTokenFilter(DeviceToken token) : IEndpointFilter
{
    private const string Scheme = "Bearer ";

    private readonly DeviceToken token = token ?? throw new ArgumentNullException(nameof(token));

    /// <inheritdoc />
    public ValueTask<object> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);

        string header = context.HttpContext.Request.Headers.Authorization;
        var presented = header is not null && header.StartsWith(Scheme, StringComparison.OrdinalIgnoreCase)
            ? header[Scheme.Length..].Trim()
            : string.Empty;

        return presented.Length > 0 && token.Matches(presented)
            ? next(context)
            : ValueTask.FromResult<object>(Results.Unauthorized());
    }
}
