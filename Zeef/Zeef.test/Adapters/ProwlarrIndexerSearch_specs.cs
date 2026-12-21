using Zeef.infrastructure.Adapters.Prowlarr;

namespace Zeef.test.Adapters;

public sealed class ProwlarrIndexerSearch_specs
{
    [Test]
    public void maps_a_search_result()
    {
        var release = ProwlarrIndexerSearch.Map(new ProwlarrIndexerSearch.ReleaseResource
        {
            Title = "Tool v2",
            IndexerId = 7,
            Indexer = "LinuxTracker",
            InfoHash = " ABCDEF ",
            Size = 1234,
            Seeders = 12,
            PublishDate = new DateTime(2026, 12, 01, 10, 00, 00, DateTimeKind.Unspecified),
            MagnetUrl = "magnet:?xt=urn:btih:abc",
            IndexerFlags = ["freeleech", "internal"],
        });

        release.Should().BeEquivalentTo(new
        {
            Title = "Tool v2",
            IndexerId = 7,
            InfoHash = "abcdef",
            Seeders = 12,
            Trusted = true,
        });
        release.PublishedOn.Kind.Should().Be(DateTimeKind.Utc);
    }

    [Test]
    public void no_seeders_reported_is_zero_seeders()
    {
        ProwlarrIndexerSearch.Map(new ProwlarrIndexerSearch.ReleaseResource { Title = "x" }).Seeders.Should().Be(0);
    }

    [Test]
    public void searches_the_torznab_categories()
    {
        ProwlarrIndexerSearch.Categories[Category.Software].Should().Equal(4000);
        ProwlarrIndexerSearch.Categories[Category.Games].Should().Equal(4050, 1000);
    }
}
