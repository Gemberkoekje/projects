using static Zeef.test.TestHelpers.Fixtures;

namespace Zeef.test.Models;

public sealed class SoftwareDownload_specs
{
    private static readonly FileEntry[] Files = [File(0, "Tool/setup.exe", 100), File(1, "Tool/Visit.url", 1)];

    [Test]
    public void a_download_needs_a_category()
    {
        SoftwareDownload.Choose("tool", Category.None, Ranked()).IsValid.Should().BeFalse();
    }

    [Test]
    public void a_download_needs_a_link()
    {
        var linkless = Ranked() with { Release = Release() with { MagnetUrl = string.Empty, DownloadUrl = string.Empty } };

        SoftwareDownload.Choose("tool", Category.Software, linkless).IsValid.Should().BeFalse();
    }

    [Test]
    public void the_happy_path_ends_seeding_then_done()
    {
        using var clock = Clock.SetTimeForCurrentContext(() => Now);

        var download = Chosen()
            .TorrentAdded("ABC").Value
            .Inspected(Files, new FileListVerdict { Accepted = true, Deselected = [1] }).Value
            .DownloadStarted().Value
            .DownloadCompleted("/data/@Downloads/complete/software").Value;

        download.State.Should().Be(DownloadState.Scanning);
        download.InfoHash.Should().Be("abc");
        download.WantedFiles.Select(f => f.Index).Should().Equal(0);

        var scanned = download.Scanned([], new ScanVerdict { Clean = true, Releasable = true }).Value;
        scanned.State.Should().Be(DownloadState.Scanning, because: "promoting is the next step");
        scanned.ScanPassed.Should().BeTrue();

        var seeding = scanned.Promoted("/data/Software/Tool").Value;
        seeding.State.Should().Be(DownloadState.Seeding);
        seeding.SeedingFinished().Value.State.Should().Be(DownloadState.Done);
    }

    [Test]
    public void a_rejected_file_list_ends_the_download()
    {
        var download = Chosen().TorrentAdded("abc").Value
            .Inspected(Files, new FileListVerdict { Accepted = false, Reasons = ["Wachtwoord-lokker"] }).Value;

        download.State.Should().Be(DownloadState.Rejected);
        download.Reasons.Should().Equal("Wachtwoord-lokker");
        download.NeedsWorker.Should().BeFalse();
        download.DownloadStarted().IsValid.Should().BeFalse();
    }

    [Test]
    public void no_metadata_rejects()
    {
        Chosen().TorrentAdded("abc").Value.MetadataNotReceived().Value.State.Should().Be(DownloadState.Rejected);
    }

    [Test]
    public void a_failed_scan_quarantines_and_a_releasable_one_can_be_released_once()
    {
        var quarantined = Scanning().Scanned([], new ScanVerdict { Clean = false, Releasable = true, Reasons = ["Niet te scannen"] }).Value;

        quarantined.State.Should().Be(DownloadState.Quarantined);
        quarantined.NeedsWorker.Should().BeTrue(because: "the worker purges it after 14 days");

        var released = quarantined.ReleaseFromQuarantine().Value;
        released.ReleaseFromQuarantine().IsValid.Should().BeFalse();
        released.Purge().IsValid.Should().BeFalse(because: "a released one is promoted, not purged");

        var promoted = released.Promoted("/data/Software/Tool").Value;
        promoted.State.Should().Be(DownloadState.Done, because: "it left qBittorrent at quarantine, so there is nothing to seed");
    }

    [Test]
    public void a_clamav_hit_is_never_released()
    {
        var quarantined = Scanning().Scanned([], new ScanVerdict { Clean = false, Releasable = false, Reasons = ["ClamAV vond Eicar"] }).Value;

        quarantined.ReleaseFromQuarantine().IsValid.Should().BeFalse();
        quarantined.Promoted("/data/Software/Tool").IsValid.Should().BeFalse();
        quarantined.Purge().Value.State.Should().Be(DownloadState.Purged);
    }

    [Test]
    public void promotion_needs_a_passed_scan()
    {
        Scanning().Promoted("/data/Software/Tool").IsValid.Should().BeFalse();
    }

    [Test]
    public void a_running_download_can_be_cancelled_and_a_finished_one_not()
    {
        Chosen().Cancel().Value.State.Should().Be(DownloadState.Cancelled);
        Scanning().Cancel().IsValid.Should().BeTrue();
        Chosen().Cancel().Value.Cancel().IsValid.Should().BeFalse();
    }

    [Test]
    public void steps_out_of_order_are_refused()
    {
        Chosen().DownloadStarted().IsValid.Should().BeFalse();
        Chosen().DownloadCompleted("/x").IsValid.Should().BeFalse();
        Chosen().TorrentAdded("abc").Value.TorrentAdded("abc").IsValid.Should().BeFalse();
    }

    private static SoftwareDownload Chosen() => SoftwareDownload.Choose("debian", Category.Software, Ranked()).Value;

    private static SoftwareDownload Scanning() => Chosen()
        .TorrentAdded("abc").Value
        .Inspected(Files, new FileListVerdict { Accepted = true }).Value
        .DownloadStarted().Value
        .DownloadCompleted("/data/@Downloads/complete/software").Value;
}
