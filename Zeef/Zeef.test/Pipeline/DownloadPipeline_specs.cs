using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Zeef.application.Pipeline;
using static Zeef.test.TestHelpers.Fixtures;

namespace Zeef.test.Pipeline;

[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public sealed class DownloadPipeline_specs
{
    private const string Staging = "/data/@Downloads/complete/software";

    private readonly ITorrentClient torrents = Substitute.For<ITorrentClient>();
    private readonly ISoftwareLibrary library = Substitute.For<ISoftwareLibrary>();
    private readonly IMalwareScanner scanner = Substitute.For<IMalwareScanner>();
    private readonly ScanProgress progress = new();
    private readonly DownloadPipeline pipeline;

    public DownloadPipeline_specs()
    {
        scanner.MaxStreamBytes.Returns(1000L << 20);
        library.QuarantineFolder(Arg.Any<SoftwareDownloadId>()).Returns("/data/@Downloads/quarantine/x");
#pragma warning disable IDISP004 // Don't ignore created IDisposable: DownloadScanner disposes every stream it opens.
        library.OpenRead(Arg.Any<string>(), Arg.Any<FileEntry>()).Returns(_ => Result.For<Stream>(new MemoryStream([1, 2, 3])));
#pragma warning restore IDISP004
        library.ProbeAsync(Arg.Any<string>(), Arg.Any<FileEntry>(), Arg.Any<CancellationToken>()).Returns(Result.For(FileKind.Executable));
        library.PromoteAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<IReadOnlyCollection<FileEntry>>(), Arg.Any<CancellationToken>())
            .Returns(call => Result.For($"/data/{call.ArgAt<string>(0)}"));
        library.QuarantineAsync(default, default!, default!, default!, default).ReturnsForAnyArgs(Result.OK);
        library.PurgeAsync(default, default).ReturnsForAnyArgs(Result.OK);
        torrents.RemoveAsync(default!, default, default).ReturnsForAnyArgs(Result.OK);
        torrents.SkipFilesAsync(default!, default!, default).ReturnsForAnyArgs(Result.OK);
        torrents.StartAsync(default!, default).ReturnsForAnyArgs(Result.OK);
        pipeline = new DownloadPipeline(torrents, library, new DownloadScanner(library, scanner, progress), NullLogger<DownloadPipeline>.Instance);
    }

    [Test]
    public async Task a_chosen_release_is_added_stopped_at_its_metadata_and_tagged()
    {
        var download = Chosen();
        torrents.AddAsync(download.Release, Category.Software, DownloadPipeline.Tag(download.Id), Arg.Any<CancellationToken>()).Returns(Result.For("abc"));

        var next = await pipeline.AdvanceAsync(download, Now);

        next.Value.State.Should().Be(DownloadState.FetchingMetadata);
        next.Value.InfoHash.Should().Be("abc");
    }

    [Test]
    public async Task without_metadata_it_waits_ten_minutes_then_gives_up()
    {
        var download = Fetching();
        torrents.StatusAsync("abc", Arg.Any<CancellationToken>()).Returns(Result.For(new TorrentStatus { HasMetadata = false }));

        (await pipeline.AdvanceAsync(download, Now.AddMinutes(9))).Value.State.Should().Be(DownloadState.FetchingMetadata);

        var given = await pipeline.AdvanceAsync(download, Now.AddMinutes(11));
        given.Value.State.Should().Be(DownloadState.Rejected);
        await torrents.Received(1).RemoveAsync("abc", deleteFiles: true, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task a_clean_file_list_deselects_the_ads_and_starts()
    {
        var download = Fetching();
        HasFiles(File(0, "Tool/setup.exe", 4L << 30), File(1, "Tool/Visit us.url", 1));

        var next = await pipeline.AdvanceAsync(download, Now);

        next.Value.State.Should().Be(DownloadState.Downloading);
        await torrents.Received(1).SkipFilesAsync("abc", Arg.Is<IReadOnlyCollection<int>>(i => i.SequenceEqual(new[] { 1 })), Arg.Any<CancellationToken>());
        await torrents.Received(1).StartAsync("abc", Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task a_bad_file_list_removes_the_torrent_before_any_payload()
    {
        var download = Fetching();
        HasFiles(File(0, "Tool/setup.exe", 4L << 30), File(1, "Tool/Start here.lnk", 1));

        var next = await pipeline.AdvanceAsync(download, Now);

        next.Value.State.Should().Be(DownloadState.Rejected);
        await torrents.Received(1).RemoveAsync("abc", deleteFiles: true, Arg.Any<CancellationToken>());
        await torrents.DidNotReceiveWithAnyArgs().StartAsync(default!, default);
    }

    [Test]
    public async Task a_complete_download_goes_to_the_scan_with_its_save_path()
    {
        var download = Downloading();
        torrents.StatusAsync("abc", Arg.Any<CancellationToken>()).Returns(Result.For(new TorrentStatus { HasMetadata = true, Complete = true, SavePath = Staging }));

        var next = await pipeline.AdvanceAsync(download, Now);

        next.Value.State.Should().Be(DownloadState.Scanning);
        next.Value.SavePath.Should().Be(Staging);
    }

    [Test]
    public async Task a_clean_scan_hardlinks_into_the_library_and_seeds()
    {
        scanner.ScanAsync(Arg.Any<Stream>(), Arg.Any<CancellationToken>()).Returns(Result.For(new MalwareScan { Outcome = ScanOutcome.Clean }));

        var next = await pipeline.AdvanceAsync(Scanning(), Now);

        next.Value.State.Should().Be(DownloadState.Seeding);
        next.Value.LibraryPath.Should().Be("/data/Software/Debian 13.2 amd64 DVD-1");
        await library.Received(1).PromoteAsync("Software/Debian 13.2 amd64 DVD-1", Staging, Arg.Any<IReadOnlyCollection<FileEntry>>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task the_scan_reports_its_progress_for_the_page_and_forgets_it_when_done()
    {
        var download = Scanning();
        var seen = new List<(int Done, int Total)>();
        scanner.ScanAsync(Arg.Any<Stream>(), Arg.Any<CancellationToken>()).Returns(_ =>
        {
            seen.Add(progress.Of(download.Id));
            return Result.For(new MalwareScan { Outcome = ScanOutcome.Clean });
        });

        await pipeline.AdvanceAsync(download, Now);

        var total = download.WantedFiles.Count();
        seen.Should().Equal(Enumerable.Range(0, total).Select(done => (done, total)));
        progress.Of(download.Id).Should().Be((0, 0));
    }

    [Test]
    public async Task a_virus_takes_it_out_of_qbittorrent_into_quarantine_for_good()
    {
        scanner.ScanAsync(Arg.Any<Stream>(), Arg.Any<CancellationToken>()).Returns(Result.For(new MalwareScan { Outcome = ScanOutcome.Infected, Signature = "Eicar-Test-Signature" }));

        var next = await pipeline.AdvanceAsync(Scanning(), Now);

        next.Value.State.Should().Be(DownloadState.Quarantined);
        next.Value.Releasable.Should().BeFalse();
        await torrents.Received(1).RemoveAsync("abc", deleteFiles: false, Arg.Any<CancellationToken>());
        await library.ReceivedWithAnyArgs(1).QuarantineAsync(default, default!, default!, default!, default);
        await library.DidNotReceiveWithAnyArgs().PromoteAsync(default!, default!, default!, default);
    }

    [Test]
    public async Task an_unreachable_scanner_leaves_it_waiting()
    {
        scanner.ScanAsync(Arg.Any<Stream>(), Arg.Any<CancellationToken>()).Returns(Result.WithMessages<MalwareScan>(ValidationMessage.Error("ClamAV is niet bereikbaar.")));

        var next = await pipeline.AdvanceAsync(Scanning(), Now);

        next.IsValid.Should().BeFalse();
        await library.DidNotReceiveWithAnyArgs().PromoteAsync(default!, default!, default!, default);
    }

    [Test]
    public async Task a_file_over_the_scanner_limit_is_not_sent_and_passes_only_as_plain_data()
    {
        library.ProbeAsync(Arg.Any<string>(), Arg.Any<FileEntry>(), Arg.Any<CancellationToken>()).Returns(Result.For(FileKind.PlainData));
        var big = Scanning(File(0, "Game/data01.bin", 4L << 30));

        var next = await pipeline.AdvanceAsync(big, Now);

        next.Value.State.Should().Be(DownloadState.Seeding);
        next.Value.Scans.Single().Outcome.Should().Be(ScanOutcome.Unscannable);
        await scanner.DidNotReceiveWithAnyArgs().ScanAsync(default!, default);
    }

    [Test]
    public async Task a_failed_hardlink_keeps_the_scan_and_retries_only_the_promotion()
    {
        scanner.ScanAsync(Arg.Any<Stream>(), Arg.Any<CancellationToken>()).Returns(Result.For(new MalwareScan { Outcome = ScanOutcome.Clean }));
        library.PromoteAsync(default!, default!, default!, default).ReturnsForAnyArgs(Result.WithMessages<string>(ValidationMessage.Error("Hardlink mislukt")));

        var scanned = (await pipeline.AdvanceAsync(Scanning(), Now)).Value;
        scanned.ScanPassed.Should().BeTrue();
        scanned.State.Should().Be(DownloadState.Scanning);

        library.PromoteAsync(default!, default!, default!, default).ReturnsForAnyArgs(Result.For("/data/Software/x"));
        scanner.ClearReceivedCalls();

        (await pipeline.AdvanceAsync(scanned, Now)).Value.State.Should().Be(DownloadState.Seeding);
        await scanner.DidNotReceiveWithAnyArgs().ScanAsync(default!, default);
    }

    [Test]
    public async Task when_seeding_stops_the_torrent_and_its_staging_copy_go()
    {
        var seeding = Seeding();
        torrents.StatusAsync("abc", Arg.Any<CancellationToken>()).Returns(Result.For(new TorrentStatus { HasMetadata = true, Complete = true, SeedingStopped = true }));

        (await pipeline.AdvanceAsync(seeding, Now)).Value.State.Should().Be(DownloadState.Done);
        await torrents.Received(1).RemoveAsync("abc", deleteFiles: true, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task a_released_quarantine_is_promoted_from_the_quarantine_folder_which_then_goes()
    {
        var released = AtNow(() => Quarantined(releasable: true).ReleaseFromQuarantine().Value);

        var next = await pipeline.AdvanceAsync(released, Now);

        next.Value.State.Should().Be(DownloadState.Done);
        await library.Received(1).PromoteAsync(Arg.Any<string>(), "/data/@Downloads/quarantine/x", Arg.Any<IReadOnlyCollection<FileEntry>>(), Arg.Any<CancellationToken>());
        await library.Received(1).PurgeAsync(released.Id, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task a_quarantine_is_purged_after_fourteen_days()
    {
        var quarantined = Quarantined(releasable: false);

        (await pipeline.AdvanceAsync(quarantined, Now.AddDays(13))).Value.State.Should().Be(DownloadState.Quarantined);
        (await pipeline.AdvanceAsync(quarantined, Now.AddDays(15))).Value.State.Should().Be(DownloadState.Purged);
    }

    [Test]
    public async Task a_torrent_removed_by_hand_cancels_the_download()
    {
        torrents.StatusAsync("abc", Arg.Any<CancellationToken>()).Returns(Result.For(TorrentStatus.Missing));

        (await pipeline.AdvanceAsync(Downloading(), Now)).Value.State.Should().Be(DownloadState.Cancelled);
    }

    private void HasFiles(params FileEntry[] files)
    {
        torrents.StatusAsync("abc", Arg.Any<CancellationToken>()).Returns(Result.For(new TorrentStatus { HasMetadata = true }));
        torrents.FilesAsync("abc", Arg.Any<CancellationToken>()).Returns(Result.For<IReadOnlyList<FileEntry>>(files));
    }

    private static SoftwareDownload Chosen() => AtNow(() => SoftwareDownload.Choose("debian", Category.Software, Ranked()).Value);

    private static SoftwareDownload Fetching() => AtNow(() => Chosen().TorrentAdded("abc").Value);

    private static SoftwareDownload Downloading(params FileEntry[] files) => AtNow(() => Fetching()
        .Inspected(files.Length > 0 ? files : [File(0, "debian.iso", 1 << 20)], new FileListVerdict { Accepted = true }).Value
        .DownloadStarted().Value);

    private static SoftwareDownload Scanning(params FileEntry[] files) => AtNow(() => Downloading(files).DownloadCompleted(Staging).Value);

    private static SoftwareDownload Seeding() => AtNow(() => Scanning()
        .Scanned([], new ScanVerdict { Clean = true, Releasable = true }).Value
        .Promoted("/data/Software/Debian").Value);

    private static SoftwareDownload Quarantined(bool releasable) => AtNow(() => Scanning()
        .Scanned([], new ScanVerdict { Clean = false, Releasable = releasable, Reasons = ["test"] }).Value);
}
