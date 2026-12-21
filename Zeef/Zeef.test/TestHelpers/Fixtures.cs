namespace Zeef.test.TestHelpers;

/// <summary>Releases, rules and file lists the specs share.</summary>
internal static class Fixtures
{
    /// <summary>The moment every spec pretends it is.</summary>
    internal static readonly DateTime Now = new(2026, 12, 20, 12, 00, 00, DateTimeKind.Utc);

    internal const int Curated = 1;
    internal const int Private = 2;
    internal const int Open = 3;
    internal const int Blocked = 4;

    /// <summary>One indexer of each tier.</summary>
    internal static readonly RuleSet Rules = new()
    {
        Tiers = new Dictionary<int, IndexerTier>
        {
            [Curated] = IndexerTier.Curated,
            [Private] = IndexerTier.Private,
            [Open] = IndexerTier.Open,
            [Blocked] = IndexerTier.Blocked,
        },
        Allowlist = ["GOODGROUP"],
        Blocklist = ["BADGROUP"],
    };

    /// <summary>A plain, acceptable release on the curated indexer: a week old, 64 seeders.</summary>
    internal static Release Release(string title = "Debian 13.2 amd64 DVD-1", int indexer = Curated, int seeders = 64, long size = 4L << 30, string hash = "")
        => new()
        {
            Title = title,
            IndexerId = indexer,
            Indexer = indexer switch { Curated => "LinuxTracker", Private => "PrivateHD", Open => "OpenBay", _ => "Nope" },
            InfoHash = hash,
            Size = size,
            Seeders = seeders,
            PublishedOn = Now.AddDays(-7),
            MagnetUrl = "magnet:?xt=urn:btih:0123456789abcdef0123456789abcdef01234567",
        };

    /// <summary>The default release, ranked.</summary>
    internal static RankedRelease Ranked() => Ranked(Release());

    /// <summary>The release ranked as sieve 2 would rank it with <see cref="Rules"/>.</summary>
    internal static RankedRelease Ranked(Release release)
        => ReleaseScreen.Screen([release], Rules, Now).Accepted.Single();

    /// <summary>Runs <paramref name="make"/> with the clock at <see cref="Now"/>, so events get that time.</summary>
    internal static T AtNow<T>(Func<T> make)
    {
        using var clock = Clock.SetTimeForCurrentContext(() => Now);
        return make();
    }

    internal static FileEntry File(int index, string path, long size) => new() { Index = index, Path = path, Size = size };
}
