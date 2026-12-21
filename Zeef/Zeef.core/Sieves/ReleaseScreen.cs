using System.Text.RegularExpressions;

namespace Zeef.core.Sieves;

/// <summary>
/// Sieve 2 of the software path (DESIGN.md 4.2): the hard rejects on a search's result list, and
/// the score that ranks what is left. Pure: the same results and rules always give the same answer.
/// </summary>
public static partial class ReleaseScreen
{
    /// <summary>A brand-new release with this many seeders looks like a fake swarm.</summary>
    internal const int FakeSwarmSeeders = 1_000;

    /// <summary>How young "brand-new" is.</summary>
    internal static readonly TimeSpan FakeSwarmAge = TimeSpan.FromHours(6);

    /// <summary>Screens the results of one search.</summary>
    /// <param name="results">What Prowlarr found, from every indexer.</param>
    /// <param name="rules">The current rules.</param>
    /// <param name="now">The moment of the search (UTC), for the age check.</param>
    /// <returns>The ranked releases, best first, and the rejected ones with their reasons.</returns>
    public static Screening Screen(IEnumerable<Release> results, RuleSet rules, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(results);
        ArgumentNullException.ThrowIfNull(rules);

        var accepted = new List<RankedRelease>();
        var rejected = new List<RejectedRelease>();

        // The same torrent on several indexers is one choice, shown once, from its best source.
        foreach (var copies in results.GroupBy(r => string.IsNullOrEmpty(r.InfoHash) ? $"{r.IndexerId}|{r.DownloadUrl}|{r.Title}" : r.InfoHash.ToLowerInvariant()))
        {
            var best = copies
                .OrderByDescending(r => Rank(rules.TierOf(r.IndexerId)))
                .ThenByDescending(r => r.Seeders)
                .First();
            var indexers = copies.Select(r => r.Indexer).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            var seeders = copies.Max(r => r.Seeders);

            var reasons = Rejects(best, seeders, rules);
            if (reasons.Count > 0)
            {
                rejected.Add(new RejectedRelease { Release = best, Reasons = reasons });
                continue;
            }

            var lines = Score(best, seeders, indexers.Length, rules, now);
            var score = lines.Sum(l => l.Points);
            accepted.Add(new RankedRelease
            {
                Release = best,
                Score = score,
                Lines = lines,
                Badge = BadgeOf(score, rules),
                AlsoOn = [.. indexers.Where(i => !string.Equals(i, best.Indexer, StringComparison.OrdinalIgnoreCase))],
            });
        }

        return new Screening
        {
            Accepted = [.. accepted.OrderByDescending(r => r.Score).ThenByDescending(r => r.Release.Seeders)],
            Rejected = rejected,
        };
    }

    /// <summary>The release group a title names, e.g. "FOO" in "Tool.v2.1-FOO" or "[FOO] Tool".</summary>
    /// <param name="title">The release name.</param>
    /// <returns>The group, or empty.</returns>
    public static string Group(string title)
    {
        ArgumentNullException.ThrowIfNull(title);

        var match = GroupPattern().Match(title.Trim());
        if (!match.Success)
        {
            return string.Empty;
        }

        return match.Groups["front"].Success ? match.Groups["front"].Value : match.Groups["back"].Value;
    }

    private static Badge BadgeOf(int score, RuleSet rules)
    {
        if (score >= rules.GreenFrom)
        {
            return Badge.Green;
        }

        return score >= rules.OrangeFrom ? Badge.Orange : Badge.Hidden;
    }

    private static List<string> Rejects(Release release, int seeders, RuleSet rules)
    {
        var reasons = new List<string>();

        var tier = rules.TierOf(release.IndexerId);
        if (tier is IndexerTier.Open or IndexerTier.Blocked)
        {
            reasons.Add($"{release.Indexer} is niet vertrouwd voor software (zet het op Regels hoger).");
        }

        if (seeders < rules.MinimumSeeders)
        {
            reasons.Add($"Minder dan {rules.MinimumSeeders} seeders ({seeders}).");
        }

        var claimed = ClaimedSize(release.Title);
        if (claimed > 0 && release.Size > 0 && release.Size < claimed / 10)
        {
            reasons.Add($"De titel belooft {ByteSize.Format(claimed)}, de download is {ByteSize.Format(release.Size)}.");
        }

        foreach (var word in rules.BlockedWords.Where(w => release.Title.Contains(w, StringComparison.OrdinalIgnoreCase)))
        {
            reasons.Add($"Verdacht woord in de titel: '{word}'.");
        }

        foreach (var name in Names(release).Where(n => rules.Blocklist.Contains(n, StringComparer.OrdinalIgnoreCase)))
        {
            reasons.Add($"'{name}' staat op de blokkeerlijst.");
        }

        return reasons;
    }

    private static List<ScoreLine> Score(Release release, int seeders, int indexerCount, RuleSet rules, DateTime now)
    {
        var lines = new List<ScoreLine>();

        switch (rules.TierOf(release.IndexerId))
        {
            case IndexerTier.Private:
                lines.Add(new ScoreLine { Reason = $"Privétracker ({release.Indexer})", Points = 40 });
                break;
            case IndexerTier.Curated:
                lines.Add(new ScoreLine { Reason = $"Gecontroleerde uploaders ({release.Indexer})", Points = 15 });
                break;
            default:
                break;
        }

        if (indexerCount >= 2)
        {
            lines.Add(new ScoreLine { Reason = $"Dezelfde torrent op {indexerCount} indexers", Points = 15 });
        }

        if (release.Trusted)
        {
            lines.Add(new ScoreLine { Reason = "Intern of vertrouwde uploader", Points = 10 });
        }

        lines.Add(new ScoreLine { Reason = $"{seeders} seeders", Points = SeederPoints(seeders) });

        if (Names(release).Any(n => rules.Allowlist.Contains(n, StringComparer.OrdinalIgnoreCase)))
        {
            lines.Add(new ScoreLine { Reason = "Op de lijst van goede uploaders en groepen", Points = 15 });
        }

        if (seeders > FakeSwarmSeeders && release.PublishedOn > now - FakeSwarmAge)
        {
            lines.Add(new ScoreLine { Reason = $"Nog geen 6 uur oud en toch {seeders} seeders: nep-zwerm?", Points = -30 });
        }

        return lines;
    }

    /// <summary>5 × log₂(seeders), at most 20.</summary>
    internal static int SeederPoints(int seeders)
        => seeders <= 1 ? 0 : Math.Min(20, (int)Math.Round(5 * Math.Log2(seeders), MidpointRounding.AwayFromZero));

    /// <summary>The largest size a title mentions ("40 GB", "1.5GiB"), or 0.</summary>
    internal static long ClaimedSize(string title)
        => SizePattern().Matches(title)
            .Select(m => ByteSize.Parse(m.Groups["number"].Value, m.Groups["unit"].Value))
            .DefaultIfEmpty(0)
            .Max();

    private static IEnumerable<string> Names(Release release)
    {
        if (!string.IsNullOrWhiteSpace(release.Uploader))
        {
            yield return release.Uploader.Trim();
        }

        var group = Group(release.Title);
        if (group.Length > 0)
        {
            yield return group;
        }
    }

    private static int Rank(IndexerTier tier) => tier switch
    {
        IndexerTier.Private => 3,
        IndexerTier.Curated => 2,
        IndexerTier.Open or IndexerTier.None => 1,
        _ => 0,
    };

    [GeneratedRegex(@"(?<number>\d+(?:[.,]\d+)?)\s?(?<unit>[KMGT]i?B)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex SizePattern();

    [GeneratedRegex(@"^\[(?<front>[^\]]+)\]|-(?<back>[A-Za-z0-9]+)$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex GroupPattern();
}
