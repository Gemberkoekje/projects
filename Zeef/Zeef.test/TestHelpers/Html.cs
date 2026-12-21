using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;

namespace Zeef.test.TestHelpers;

/// <summary>Reading pages and posting their forms, as a browser would.</summary>
internal static partial class Html
{
    /// <summary>A page's text with the HTML entities decoded, so specs can look for Dutch quotes and accents.</summary>
    /// <param name="client">The client.</param>
    /// <param name="page">The address.</param>
    /// <returns>The page.</returns>
    internal static async Task<string> PageAsync(this HttpClient client, string page)
    {
        using var response = await client.GetAsync(new Uri(page, UriKind.Relative));
        response.StatusCode.Should().Be(HttpStatusCode.OK, $"{page} shows");
        return WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
    }

    /// <summary>What a reader sees of <paramref name="html"/>: no tags, whitespace as single spaces.</summary>
    /// <param name="html">A page or part of one.</param>
    /// <returns>The text.</returns>
    internal static string Text(string html)
        => Regex.Replace(Regex.Replace(html, "<[^>]*>", string.Empty, RegexOptions.None, TimeSpan.FromSeconds(1)), @"\s+", " ", RegexOptions.None, TimeSpan.FromSeconds(1));

    /// <summary>The card (<c>article</c>) on <paramref name="html"/> that mentions <paramref name="title"/>.</summary>
    /// <param name="html">The page.</param>
    /// <param name="title">The release's title.</param>
    /// <returns>The card's markup.</returns>
    internal static string Card(string html, string title)
        => html.Split("<article").Single(card => card.Contains($">{title}<", StringComparison.Ordinal));

    /// <summary>Posts a form the way <paramref name="page"/> would, with its antiforgery token.</summary>
    /// <param name="client">The client.</param>
    /// <param name="page">The page the form is on.</param>
    /// <param name="action">Where the form posts.</param>
    /// <param name="fields">The fields.</param>
    /// <returns>The response.</returns>
    internal static async Task<HttpResponseMessage> SubmitAsync(this HttpClient client, string page, string action, params (string Name, string Value)[] fields)
    {
        var html = await client.GetStringAsync(new Uri(page, UriKind.Relative));
        var token = Token().Match(html);
        token.Success.Should().BeTrue($"{page} has a form");

        using var form = new FormUrlEncodedContent(fields
            .Select(f => new KeyValuePair<string, string>(f.Name, f.Value))
            .Append(new KeyValuePair<string, string>("__RequestVerificationToken", token.Groups[1].Value)));
        return await client.PostAsync(new Uri(action, UriKind.Relative), form);
    }

    /// <summary>The values of the hidden inputs called <paramref name="name"/>, in page order.</summary>
    /// <param name="html">The page.</param>
    /// <param name="name">The input's name.</param>
    /// <returns>The values.</returns>
    internal static string[] Hidden(string html, string name)
        => [.. Regex.Matches(html, $"""<input type="hidden" name="{Regex.Escape(name)}" value="([^"]*)" />""", RegexOptions.None, TimeSpan.FromSeconds(1)).Select(m => m.Groups[1].Value)];

    [GeneratedRegex("""name="__RequestVerificationToken" type="hidden" value="([^"]+)" """, RegexOptions.None, 1000)]
    private static partial Regex Token();
}
