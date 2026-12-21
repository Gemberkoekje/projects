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
        using var qBittorrent = new FakeQBittorrent(request => request.RequestUri?.AbsolutePath == "/api/v2/torrents/info"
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
    public async Task a_refused_key_says_so_without_retrying()
    {
        using var qBittorrent = new FakeQBittorrent(_ => new HttpResponseMessage(HttpStatusCode.Forbidden) { Content = new StringContent("Forbidden") });
        using var http = Http(qBittorrent);
        using var downloads = new HttpClient();
        var client = Client(http, downloads);

        var status = await client.StatusAsync("0123456789abcdef0123456789abcdef01234567");

        status.Messages.Should().ContainSingle().Which.Message.Should().Be("qBittorrent weigert de API-sleutel van Zeef.");
        qBittorrent.Paths.Should().ContainSingle();
    }

    private static HttpClient Http(FakeQBittorrent qBittorrent)
        => new(qBittorrent, disposeHandler: false) { BaseAddress = new Uri("http://qbittorrent.test/") };

    private static QBittorrentTorrentClient Client(HttpClient http, HttpClient downloads)
        => new(
            http,
            downloads,
            new QBittorrentSettings { ApiKey = "the-api-key", CompletePath = "/data/@Downloads/complete" },
            NullLogger<QBittorrentTorrentClient>.Instance);

    /// <summary>Answers every request with <paramref name="answer"/> and records its path and Authorization header.</summary>
    private sealed class FakeQBittorrent(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler
    {
        public List<string> Paths { get; } = [];

        public List<string> Authorizations { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Paths.Add(request.RequestUri?.AbsolutePath ?? string.Empty);
            Authorizations.Add(request.Headers.Authorization?.ToString() ?? string.Empty);
            return Task.FromResult(answer(request));
        }
    }
}
