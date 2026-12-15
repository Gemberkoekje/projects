using System.Text;

namespace GemberMarket.Core.Text;

/// <summary>
/// Text templates from <c>content/text/</c> with tokens in braces, such as "{driver}: via {road}". Content
/// validation checks that a template uses only the tokens its caller fills.
/// </summary>
public static class TextTemplate
{
    /// <summary>The tokens a template uses, in order, without braces.</summary>
    /// <param name="template">The template.</param>
    /// <returns>The token names; an unclosed brace gives the rest of the text as a token.</returns>
    public static IReadOnlyList<string> Tokens(string template)
    {
        ArgumentNullException.ThrowIfNull(template);
        var tokens = new List<string>();
        var at = 0;
        while ((at = template.IndexOf('{', at)) >= 0)
        {
            var end = template.IndexOf('}', at + 1);
            if (end < 0)
            {
                tokens.Add(template[(at + 1)..]);
                break;
            }

            tokens.Add(template[(at + 1)..end]);
            at = end + 1;
        }

        return tokens;
    }

    /// <summary>The tokens a template uses that are not in <paramref name="allowed"/>.</summary>
    /// <param name="template">The template.</param>
    /// <param name="allowed">The tokens its caller fills.</param>
    /// <returns>The unknown tokens; empty when the template is fine.</returns>
    public static IReadOnlyList<string> UnknownTokens(string template, params string[] allowed) =>
        Tokens(template).Where(t => !allowed.Contains(t, StringComparer.Ordinal)).Distinct(StringComparer.Ordinal).ToList();

    /// <summary>Fills a template's tokens with values. A token with no value is left as it is.</summary>
    /// <param name="template">The template.</param>
    /// <param name="values">Token names and their values.</param>
    /// <returns>The text.</returns>
    public static string Fill(string template, params (string Token, string Value)[] values)
    {
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(values);
        var text = new StringBuilder(template.Length + 32);
        var at = 0;
        while (at < template.Length)
        {
            var open = template.IndexOf('{', at);
            var close = open < 0 ? -1 : template.IndexOf('}', open + 1);
            if (close < 0)
            {
                text.Append(template, at, template.Length - at);
                break;
            }

            text.Append(template, at, open - at);
            var token = template.AsSpan(open + 1, close - open - 1);
            var found = false;
            foreach (var (name, value) in values)
            {
                if (token.SequenceEqual(name))
                {
                    text.Append(value);
                    found = true;
                    break;
                }
            }

            if (!found)
            {
                text.Append(template, open, close - open + 1);
            }

            at = close + 1;
        }

        return text.ToString();
    }
}
