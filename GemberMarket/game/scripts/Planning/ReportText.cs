using System.Text;

namespace GemberMarket.Presentation.Planning;

/// <summary>
/// Shows Core's Markdown day report (<c>DayReport.ToMarkdown</c>) as BBCode for a RichTextLabel: headings, bold,
/// italics, lists and tables. Only the Markdown the report uses.
/// </summary>
public static class ReportText
{
    /// <summary>Converts the report.</summary>
    /// <param name="markdown">The report.</param>
    /// <returns>BBCode.</returns>
    public static string ToBbCode(string markdown)
    {
        ArgumentNullException.ThrowIfNull(markdown);
        var output = new StringBuilder();
        var table = new List<string[]>();
        foreach (var raw in markdown.Replace("\r", "", StringComparison.Ordinal).Split('\n'))
        {
            var line = raw.TrimEnd();
            if (line.StartsWith('|'))
            {
                var cells = line.Trim('|').Split('|').Select(c => c.Trim()).ToArray();
                if (!cells.All(c => c.Length > 0 && c.All(ch => ch is '-' or ':')))
                {
                    table.Add(cells);
                }

                continue;
            }

            Flush(table, output);
            if (line.StartsWith("# ", StringComparison.Ordinal))
            {
                output.Append("[font_size=28][color=#1F5C4A][b]").Append(Inline(line[2..])).Append("[/b][/color][/font_size]\n");
            }
            else if (line.StartsWith("## ", StringComparison.Ordinal))
            {
                output.Append("\n[font_size=22][color=#1F5C4A][b]").Append(Inline(line[3..])).Append("[/b][/color][/font_size]\n");
            }
            else
            {
                output.Append(Inline(line)).Append('\n');
            }
        }

        Flush(table, output);
        return output.ToString();
    }

    private static void Flush(List<string[]> table, StringBuilder output)
    {
        if (table.Count == 0)
        {
            return;
        }

        var columns = table.Max(r => r.Length);
        output.Append("[table=").Append(columns).Append(']');
        for (var r = 0; r < table.Count; r++)
        {
            for (var c = 0; c < columns; c++)
            {
                var cell = c < table[r].Length ? Inline(table[r][c]) : "";
                output.Append("[cell padding=0,2,16,2]").Append(r == 0 ? $"[b]{cell}[/b]" : cell).Append("[/cell]");
            }
        }

        output.Append("[/table]\n");
        table.Clear();
    }

    // **bold** and *italics*; square brackets are escaped first.
    private static string Inline(string text)
    {
        var escaped = text.Replace("[", "[lb]", StringComparison.Ordinal);
        var output = new StringBuilder();
        var bold = false;
        var italic = false;
        for (var i = 0; i < escaped.Length; i++)
        {
            if (escaped[i] == '*' && i + 1 < escaped.Length && escaped[i + 1] == '*')
            {
                output.Append(bold ? "[/b]" : "[b]");
                bold = !bold;
                i++;
            }
            else if (escaped[i] == '*')
            {
                output.Append(italic ? "[/i]" : "[i]");
                italic = !italic;
            }
            else
            {
                output.Append(escaped[i]);
            }
        }

        return output.ToString();
    }
}
