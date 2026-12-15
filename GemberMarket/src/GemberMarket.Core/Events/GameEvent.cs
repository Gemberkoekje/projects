using System.Globalization;
using System.Text;
using GemberMarket.Core.Game;

namespace GemberMarket.Core.Events;

/// <summary>
/// One fact in the day's log (BUILD_BRIEF §5.4). The fields a kind doesn't use stay empty (−1 for indexes and causes).
/// </summary>
public sealed record GameEvent
{
    /// <summary>Its place in the log, from 0.</summary>
    public required long Sequence { get; init; }

    /// <summary>Game seconds.</summary>
    public required int Time { get; init; }

    /// <summary>What happened.</summary>
    public required EventKind Kind { get; init; }

    public string Trip { get; init; } = "";

    public string Vehicle { get; init; } = "";

    public string Driver { get; init; } = "";

    public string Store { get; init; } = "";

    public string Line { get; init; } = "";

    public string Incident { get; init; } = "";

    /// <summary>A segment's index, or −1.</summary>
    public int Segment { get; init; } = -1;

    public int Cases { get; init; }

    public int Seconds { get; init; }

    /// <summary>Euros, for money events.</summary>
    public decimal Amount { get; init; }

    /// <summary>Which line of income or cost, for money events.</summary>
    public MoneyKind Money { get; init; }

    /// <summary>The change in a meter, for meter events.</summary>
    public double Change { get; init; }

    /// <summary>A meter's new level, for meter events.</summary>
    public double Level { get; init; }

    /// <summary>The cause's id in the session's cause list, or −1.</summary>
    public int Cause { get; init; } = -1;

    /// <summary>A note, bulletin or message as the feed shows it.</summary>
    public string Text { get; init; } = "";

    /// <summary>One line with every field that is set, the same on every machine: the replay hash reads it.</summary>
    /// <returns>The line.</returns>
    public string ToLogLine()
    {
        var line = new StringBuilder();
        line.Append(CultureInfo.InvariantCulture, $"{Sequence} {GameTime.Format(Time)} {Kind}");
        Field("trip", Trip);
        Field("vehicle", Vehicle);
        Field("driver", Driver);
        Field("store", Store);
        Field("line", Line);
        Field("incident", Incident);
        if (Segment >= 0)
        {
            line.Append(CultureInfo.InvariantCulture, $" segment={Segment}");
        }

        if (Cases != 0)
        {
            line.Append(CultureInfo.InvariantCulture, $" cases={Cases}");
        }

        if (Seconds != 0)
        {
            line.Append(CultureInfo.InvariantCulture, $" seconds={Seconds}");
        }

        if (Money != MoneyKind.None)
        {
            line.Append(CultureInfo.InvariantCulture, $" money={Money} amount={Amount:0.00}");
        }

        if (Change != 0 || Level != 0)
        {
            line.Append(CultureInfo.InvariantCulture, $" change={Change:0.###} level={Level:0.###}");
        }

        if (Cause >= 0)
        {
            line.Append(CultureInfo.InvariantCulture, $" cause={Cause}");
        }

        Field("text", Text);
        return line.ToString();

        void Field(string name, string value)
        {
            if (value.Length > 0)
            {
                line.Append(CultureInfo.InvariantCulture, $" {name}={value}");
            }
        }
    }
}
