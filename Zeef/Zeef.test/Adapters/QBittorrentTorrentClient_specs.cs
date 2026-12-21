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
}
