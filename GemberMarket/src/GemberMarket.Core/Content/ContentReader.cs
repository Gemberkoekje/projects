using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace GemberMarket.Core.Content;

/// <summary>Shared steps for loading content files: strict parsing, id rules and problem ordering.</summary>
internal static partial class ContentReader
{
    /// <summary>Parses a file strictly; a missing or broken file becomes a problem instead.</summary>
    public static bool TryParse<T>(IContentSource source, string path, List<ContentProblem> problems, [MaybeNullWhen(false)] out T value)
        where T : class
    {
        value = null;
        if (!source.Exists(path))
        {
            problems.Add(new ContentProblem(ProblemSeverity.Error, path, "$", "file is missing"));
            return false;
        }

        try
        {
            value = JsonSerializer.Deserialize<T>(source.ReadText(path), ContentJson.Options);
        }
        catch (JsonException ex)
        {
            problems.Add(new ContentProblem(ProblemSeverity.Error, path, ex.Path ?? "$", ex.Message));
            return false;
        }

        if (value is null)
        {
            problems.Add(new ContentProblem(ProblemSeverity.Error, path, "$", "file is null"));
            return false;
        }

        return true;
    }

    /// <summary>Whether an id is lowercase letters and digits in hyphen-separated parts, e.g. "zuidkade-2".</summary>
    public static bool IsValidId(string id) => IdPattern().IsMatch(id);

    /// <summary>Errors first, then by file and JSON path.</summary>
    public static IReadOnlyList<ContentProblem> Sorted(IEnumerable<ContentProblem> problems) =>
        problems.OrderByDescending(p => p.Severity)
            .ThenBy(p => p.File, StringComparer.Ordinal)
            .ThenBy(p => p.JsonPath, StringComparer.Ordinal)
            .ToList();

    /// <summary>Throws when any problem is an error.</summary>
    public static void ThrowOnErrors(IReadOnlyList<ContentProblem> problems)
    {
        if (problems.Any(p => p.Severity == ProblemSeverity.Error))
        {
            throw new ContentLoadException(problems);
        }
    }

    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$", RegexOptions.CultureInvariant)]
    private static partial Regex IdPattern();
}
