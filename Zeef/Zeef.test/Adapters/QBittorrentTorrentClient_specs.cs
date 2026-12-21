using System.Net;
using System.Net.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Zeef.infrastructure.Adapters.QBittorrent;

namespace Zeef.test.Adapters;

public sealed class QBittorrentTorrentClient_specs
{
    [TestCase("metaDL", 0.0, false, false, false)]
    [TestCase("stoppedDL", 0.0, true, false, false)]
    [TestCase("downloading", 0.5, true, false, false)]
    [TestCase("checkingUP", 1.0, true, false, false)]
    [TestCase("uploading", 1.0, true, true, false)]
    [TestCase("stalledUP", 1.0, true, true, false)]
    [TestCase("stoppedUP", 1.0, true, true, true)]
    public void reads_qbittorrent_5_states(string state, double progress, bool metadata, bool complete, bool stopped)
    {
        var status = QBittorrentTorrentClient.ToStatus(new QBittorrentTorrentClient.TorrentInfo { State = state, Progress = progress, HasMetadata = true });

        status.Should().BeEquivalentTo(new { HasMetadata = metadata, Complete = complete, SeedingStopped = stopped });
    }

    [Test]
    public void reads_the_hash_from_a_magnet()
    {
        QBittorrentTorrentClient.MagnetHash("magnet:?xt=urn:btih:0123456789ABCDEF0123456789ABCDEF01234567&dn=Tool").Should().Be("0123456789abcdef0123456789abcdef01234567");
        QBittorrentTorrentClient.MagnetHash("magnet:?dn=Tool").Should().BeEmpty();
    }

    [Test]
    public void software_and_games_get_their_own_category()
    {
        QBittorrentTorrentClient.CategoryName(Category.Software).Should().Be("software");
        QBittorrentTorrentClient.CategoryName(Category.Games).Should().Be("games");
    }

    [Test]
    public async Task sends_the_api_key_with_every_request_and_never_logs_in()
    {
        using var qBittorrent = new FakeServer(request => request.RequestUri?.AbsolutePath == "/api/v2/torrents/info"
            ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("[]") }
            : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("Ok.") });
        using var http = Http(qBittorrent);
        using var downloads = new HttpClient();
        var client = Client(http, downloads);

        var added = await client.AddAsync(Fixtures.Release(), Category.Software, "zeef-1");

        added.IsValid.Should().BeTrue();
        added.Value.Should().Be("0123456789abcdef0123456789abcdef01234567");
        qBittorrent.Paths.Should().Equal(
            "/api/v2/torrents/createCategory",
            "/api/v2/torrents/createCategory",
            "/api/v2/torrents/add",
            "/api/v2/torrents/info");
        qBittorrent.Authorizations.Should().AllBe("Bearer the-api-key");
    }

    [Test]
    public async Task a_web_link_in_the_magnet_field_is_followed_to_its_magnet()
    {
        const string magnet = "magnet:?xt=urn:btih:be2028d8a1b8cb729099d74ef400ca73f3d557f0&dn=Knaben";
        using var qBittorrent = new FakeServer(request => request.RequestUri?.AbsolutePath == "/api/v2/torrents/info"
            ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("[]") }
            : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("Ok.") });
        using var prowlarr = new FakeServer(_ => new HttpResponseMessage(HttpStatusCode.MovedPermanently) { Headers = { Location = new Uri(magnet) } });
        using var http = Http(qBittorrent);
        using var downloads = new HttpClient(prowlarr, disposeHandler: false);
        var client = Client(http, downloads);

        // As Prowlarr gives Knaben's results: its own web link in the magnet field, no download link.
        var knaben = Fixtures.Release() with { MagnetUrl = "http://prowlarr.test/7/download?link=abc", DownloadUrl = string.Empty };
        var added = await client.AddAsync(knaben, Category.Games, "zeef-2");

        added.IsValid.Should().BeTrue();
        added.Value.Should().Be("be2028d8a1b8cb729099d74ef400ca73f3d557f0");
        prowlarr.Paths.Should().Equal("/7/download");
        qBittorrent.Bodies.Should().Contain(body => body.Contains(magnet, StringComparison.Ordinal));
    }

    [Test]
    public async Task a_release_without_a_link_says_so_and_adds_nothing()
    {
        using var qBittorrent = new FakeServer(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("Ok.") });
        using var http = Http(qBittorrent);
        using var downloads = new HttpClient();
        var client = Client(http, downloads);

        var linkless = Fixtures.Release() with { MagnetUrl = string.Empty, DownloadUrl = string.Empty };
        var added = await client.AddAsync(linkless, Category.Software, "zeef-3");

        added.Messages.Should().ContainSingle().Which.Message.Should().Be("De release heeft geen downloadlink.");
        qBittorrent.Paths.Should().NotContain("/api/v2/torrents/add");
    }

    [Test]
    public async Task a_refused_key_says_so_without_retrying()
    {
        using var qBittorrent = new FakeServer(_ => new HttpResponseMessage(HttpStatusCode.Forbidden) { Content = new StringContent("Forbidden") });
        using var http = Http(qBittorrent);
        using var downloads = new HttpClient();
        var client = Client(http, downloads);

        var status = await client.StatusAsync("0123456789abcdef0123456789abcdef01234567");

        status.Messages.Should().ContainSingle().Which.Message.Should().Be("qBittorrent weigert de API-sleutel van Zeef.");
        qBittorrent.Paths.Should().ContainSingle();
    }

    private static HttpClient Http(FakeServer qBittorrent)
        => new(qBittorrent, disposeHandler: false) { BaseAddress = new Uri("http://qbittorrent.test/") };

    private static QBittorrentTorrentClient Client(HttpClient http, HttpClient downloads)
        => new(
            http,
            downloads,
            new QBittorrentSettings { ApiKey = "the-api-key", CompletePath = "/data/@Downloads/complete" },
            NullLogger<QBittorrentTorrentClient>.Instance);

    /// <summary>Answers every request with <paramref name="answer"/> and records its path, Authorization header and body.</summary>
    private sealed class FakeServer(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler
    {
        public List<string> Paths { get; } = [];

        public List<string> Authorizations { get; } = [];

        public List<string> Bodies { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Paths.Add(request.RequestUri?.AbsolutePath ?? string.Empty);
            Authorizations.Add(request.Headers.Authorization?.ToString() ?? string.Empty);
            Bodies.Add(request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken));
            return answer(request);
        }
    }
}
