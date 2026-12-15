using System.Globalization;
using System.Text;
using GemberMarket.Core.Game;

namespace GemberMarket.Core.Review;

/// <summary>A day's review as Markdown: the CLI's day report and, in S3, the flat view's plain-text review.</summary>
public static class DayReport
{
    /// <summary>Writes a review.</summary>
    /// <param name="review">The review.</param>
    /// <param name="scenario">The scenario's name.</param>
    /// <param name="weekday">The day's weekday.</param>
    /// <returns>Markdown.</returns>
    public static string ToMarkdown(DayReview review, string scenario, string weekday)
    {
        ArgumentNullException.ThrowIfNull(review);
        var text = new StringBuilder();
        void Line(string line) => text.Append(line).Append('\n');
        string Euros(decimal amount) => amount.ToString("#,##0.00", CultureInfo.InvariantCulture);
        string Hours(int seconds) => (seconds / 3600.0).ToString("0.0", CultureInfo.InvariantCulture);

        Line(Invariant($"# {scenario}: day {review.Day + 1} ({weekday})"));
        Line("");
        Line(Invariant($"Balance € {Euros(review.OpeningBalance)} → € {Euros(review.ClosingBalance)} ({Signed(review.ClosingBalance - review.OpeningBalance)})"));
        Line("");
        Line("## Money");
        Line("");
        Line("| | € |");
        Line("|---|---:|");
        foreach (var income in review.Income)
        {
            Line(Invariant($"| income: {income.Kind} | {Euros(income.Amount)} |"));
        }

        foreach (var cost in review.Costs)
        {
            Line(Invariant($"| cost: {cost.Kind} | −{Euros(cost.Amount)} |"));
        }

        Line("");
        Line("## Service");
        Line("");
        Line(Invariant($"Slots hit {review.SlotsHit}, missed {review.SlotsMissed} · short deliveries {review.ShortCases} cases · spoiled {review.SpoiledCases} cases"));
        Line("");
        Line("| Store | Line | Sold | Lost sales | Empty shelf (h) |");
        Line("|---|---|---:|---:|---:|");
        foreach (var shelf in review.Shelves)
        {
            Line(Invariant($"| {shelf.Store} | {shelf.Line} | {shelf.Sold} | {shelf.Lost} | {Hours(shelf.EmptySeconds)} |"));
        }

        Line("");
        Line(Invariant($"## Failures ({review.Failures.Count})"));
        Line("");
        if (review.Failures.Count == 0)
        {
            Line("None.");
        }

        for (var i = 0; i < review.Failures.Count; i++)
        {
            var failure = review.Failures[i];
            Line(Invariant($"{i + 1}. {GameTime.Clock(failure.Event.Time)} **{failure.Text}**"));
            foreach (var step in failure.Chain)
            {
                var foreseeable = step.Cause.Foreseeable ? "foreseeable" : "unforeseeable";
                Line(Invariant($"{new string(' ', step.Depth * 3)}- {step.Cause.Text} *({step.Cause.Kind}, {foreseeable})*"));
            }
        }

        Line("");
        Line("## Owners");
        Line("");
        Line("| Owner | Goodwill | Today | Credibility |");
        Line("|---|---:|---:|---:|");
        foreach (var owner in review.Owners)
        {
            Line(Invariant($"| {owner.Name} | {owner.Goodwill:0.0} | {owner.GoodwillChange:+0.0;−0.0;0.0} | {owner.Credibility:0} |"));
        }

        Line("");
        Line("## Drivers");
        Line("");
        Line("| Driver | Shift (h) | Driving (h) | Fatigue | Tonight | Trust |");
        Line("|---|---:|---:|---:|---:|---:|");
        foreach (var driver in review.Drivers)
        {
            Line(Invariant($"| {driver.Name} | {driver.ShiftHours:0.0} | {driver.DrivingHours:0.0} | {driver.Fatigue:0} | {driver.FatigueChange:+0;−0;0} | {driver.Trust:0} |"));
        }

        return text.ToString();
    }

    private static string Signed(decimal amount) =>
        (amount < 0 ? "−€ " : "+€ ") + Math.Abs(amount).ToString("#,##0.00", CultureInfo.InvariantCulture);

    private static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
