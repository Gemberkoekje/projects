using GemberMarket.Core.Causes;
using GemberMarket.Core.Commands;
using GemberMarket.Core.Content;

namespace GemberMarket.Core.Text;

/// <summary>
/// The template keys and tokens the day simulation fills from <c>text/causes.json</c>, <c>text/events.json</c> and
/// <c>text/rejections.json</c>. Content validation checks every key is there and uses only these tokens.
/// </summary>
public static class GameTextKeys
{
    /// <summary>Cause variant: no stop with the line was planned.</summary>
    public const string NoStop = "noStop";

    /// <summary>Cause variant: the plan brought too few cases.</summary>
    public const string TooLittle = "tooLittle";

    /// <summary>Cause variant: the plan brings the goods later than they were needed.</summary>
    public const string Later = "later";

    /// <summary>Cause variant: the plan reaches the store after its slot.</summary>
    public const string AfterSlot = "afterSlot";

    /// <summary>Failure: a missed slot.</summary>
    /// <summary>The news radio's name in cause texts.</summary>
    public const string StationNews = "station.news";

    /// <summary>The music station's name in cause texts.</summary>
    public const string StationMusic = "station.music";

    public const string SlotMissed = "slotMissed";

    /// <summary>Failure: goods refused for want of room or staff.</summary>
    public const string DeliveryRefused = "deliveryRefused";

    /// <summary>Failure: less than the order arrived.</summary>
    public const string ShortDelivered = "shortDelivered";

    /// <summary>Failure: an empty shelf.</summary>
    public const string ShelfEmptied = "shelfEmptied";

    /// <summary>Failure: a spoiled batch.</summary>
    public const string BatchSpoiled = "batchSpoiled";

    /// <summary>Failure: unpaid stock thrown out to make room.</summary>
    public const string StockThrownOut = "stockThrownOut";

    /// <summary>The owner's message in the feed when they made room.</summary>
    public const string MadeRoomMessage = "madeRoomMessage";

    /// <summary>The tokens cause templates may use.</summary>
    public static readonly string[] CauseTokens =
        ["road", "minutes", "vehicle", "driver", "station", "line", "store", "cases", "time", "owner", "event"];

    /// <summary>The tokens event templates may use.</summary>
    public static readonly string[] EventTokens = ["store", "vehicle", "minutes", "cases", "line", "time", "place", "for", "owner"];

    /// <summary>The tokens rejection templates may use.</summary>
    public static readonly string[] RejectionTokens =
        ["text", "trip", "vehicle", "driver", "store", "line", "index", "time", "class", "lineClass", "cages", "needed", "cases", "hours", "limit", "km", "range"];

    /// <summary>Every key <c>text/causes.json</c> needs: one per cause kind, plus the variants.</summary>
    public static IReadOnlyList<string> CauseKeys { get; } =
        Enum.GetValues<CauseKind>().Where(k => k != CauseKind.None).Select(k => CauseKey(k, ""))
            .Concat(new[] { NoStop, TooLittle, Later, AfterSlot }.Select(v => CauseKey(CauseKind.NotPlanned, v)))
            .Concat([StationNews, StationMusic])
            .ToList();

    /// <summary>Every key <c>text/events.json</c> needs.</summary>
    public static IReadOnlyList<string> EventKeys { get; } =
        [SlotMissed, DeliveryRefused, ShortDelivered, ShelfEmptied, BatchSpoiled, StockThrownOut, MadeRoomMessage];

    /// <summary>Every key <c>text/rejections.json</c> needs: one per reason.</summary>
    public static IReadOnlyList<string> RejectionKeys { get; } =
        Enum.GetValues<RejectReason>().Where(r => r != RejectReason.None).Select(r => Camel(r.ToString())).ToList();

    /// <summary>The key of a cause kind's template, or of one of its variants.</summary>
    /// <param name="kind">The cause kind.</param>
    /// <param name="variant">A variant, or empty.</param>
    /// <returns>Such as <c>rushHour</c> or <c>notPlanned.later</c>.</returns>
    public static string CauseKey(CauseKind kind, string variant) =>
        variant.Length == 0 ? Camel(kind.ToString()) : $"{Camel(kind.ToString())}.{variant}";

    /// <summary>The key of a rejection reason's template.</summary>
    /// <param name="reason">The reason.</param>
    /// <returns>Such as <c>exceedsCapacity</c>.</returns>
    public static string RejectionKey(RejectReason reason) => Camel(reason.ToString());

    /// <summary>Fills a template from a file.</summary>
    /// <param name="file">The templates.</param>
    /// <param name="key">The key.</param>
    /// <param name="values">Token values.</param>
    /// <returns>The text.</returns>
    public static string Fill(TemplatesFile file, string key, params (string Token, string Value)[] values)
    {
        ArgumentNullException.ThrowIfNull(file);
        return TextTemplate.Fill(file.Templates[key], values);
    }

    private static string Camel(string name) => char.ToLowerInvariant(name[0]) + name[1..];
}
