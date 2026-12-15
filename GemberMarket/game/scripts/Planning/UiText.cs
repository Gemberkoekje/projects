using System.Globalization;
using GemberMarket.Core.Content;
using GemberMarket.Core.Game;
using GemberMarket.Core.Text;

namespace GemberMarket.Presentation.Planning;

/// <summary>The planning view's texts, from <c>content/text/ui.json</c> (golden rule 5).</summary>
public sealed class UiText
{
    private readonly TemplatesFile file;

    /// <summary>Wraps the loaded templates.</summary>
    /// <param name="file">The templates of <c>text/ui.json</c>.</param>
    public UiText(TemplatesFile file)
    {
        this.file = file;
    }

    /// <summary>A text, with its tokens filled.</summary>
    /// <param name="key">A key from <see cref="UiTextKeys"/>.</param>
    /// <param name="values">Token values.</param>
    /// <returns>The text; the key in brackets if the content lacks it.</returns>
    public string T(string key, params (string Token, string Value)[] values) =>
        file.Templates.ContainsKey(key) ? GameTextKeys.Fill(file, key, values) : $"[{key}]";

    /// <summary>Game seconds as "HH:mm".</summary>
    /// <param name="time">Game seconds.</param>
    /// <returns>The clock time.</returns>
    public static string Clock(int time) => GameTime.Clock(time);

    /// <summary>A whole number, invariant.</summary>
    /// <param name="value">The number.</param>
    /// <returns>The text.</returns>
    public static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

    /// <summary>An amount of euros with thousands separators.</summary>
    /// <param name="amount">The amount.</param>
    /// <returns>Such as 10,283.50.</returns>
    public static string Money(decimal amount) => amount.ToString("#,0.00", CultureInfo.InvariantCulture);
}
