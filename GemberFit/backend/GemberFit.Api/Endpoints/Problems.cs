namespace GemberFit.Api.Endpoints;

/// <summary>Turns Qowaiv validation messages into a 400 problem response.</summary>
public static class Problems
{
    /// <summary>A validation problem listing the error messages per field.</summary>
    /// <param name="messages">The messages of an invalid result.</param>
    /// <returns>A 400 response.</returns>
    public static IResult From(IEnumerable<IValidationMessage> messages)
    {
        var errors = (messages ?? [])
            .Where(message => message.Severity == ValidationSeverity.Error)
            .GroupBy(message => message.PropertyName ?? string.Empty, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Select(message => message.Message).ToArray(), StringComparer.Ordinal);

        return Results.ValidationProblem(errors);
    }
}
