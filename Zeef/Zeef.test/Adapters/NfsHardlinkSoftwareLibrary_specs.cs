using Microsoft.Extensions.Logging.Abstractions;
using Zeef.infrastructure.Adapters.Library;
using static Zeef.test.TestHelpers.Fixtures;

namespace Zeef.test.Adapters;

[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public sealed class NfsHardlinkSoftwareLibrary_specs : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory("zeef-").FullName;
    private readonly NfsHardlinkSoftwareLibrary library;

    public NfsHardlinkSoftwareLibrary_specs()
    {
        library = new NfsHardlinkSoftwareLibrary(root, NullLogger<NfsHardlinkSoftwareLibrary>.Instance);
    }

    private string Staging => Path.Combine(root, "@Downloads", "complete", "software");

    public void Dispose() => Directory.Delete(root, recursive: true);

    [TestCase("../../etc/passwd")]
    [TestCase("Tool/../../../x")]
    [TestCase("/etc/passwd")]
    public void a_torrent_path_cannot_leave_its_folder(string path)
    {
        NfsHardlinkSoftwareLibrary.Inside(Staging, path).IsValid.Should().BeFalse();
    }

    [Test]
    public void a_normal_path_stays_inside()
    {
        NfsHardlinkSoftwareLibrary.Inside(Staging, "Tool/setup.exe").Value.Should().Be(Path.Combine(Staging, "Tool", "setup.exe"));
    }

    [Test]
    public async Task promotion_hardlinks_so_the_library_and_qbittorrent_share_one_file()
    {
        var files = Stage(File(0, "Tool v2/setup.exe", 0), File(1, "Tool v2/data/a.bin", 0));

        var folder = await library.PromoteAsync("Software/Tool v2", Staging, files);

        folder.Value.Should().Be(Path.Combine(root, "Software", "Tool v2"));
        var promoted = Path.Combine(folder.Value, "data", "a.bin");
        (await System.IO.File.ReadAllTextAsync(promoted)).Should().Be("Tool v2/data/a.bin");

        // One file, two names: a change through one shows through the other.
        await System.IO.File.AppendAllTextAsync(Path.Combine(Staging, "Tool v2", "data", "a.bin"), "!");
        (await System.IO.File.ReadAllTextAsync(promoted)).Should().EndWith("!");
    }

    [Test]
    public async Task promoting_twice_is_harmless()
    {
        var files = Stage(File(0, "Tool/setup.exe", 0));

        (await library.PromoteAsync("Software/Tool", Staging, files)).IsValid.Should().BeTrue();
        (await library.PromoteAsync("Software/Tool", Staging, files)).IsValid.Should().BeTrue();
    }

    [Test]
    public async Task promotion_never_overwrites_a_different_file()
    {
        var files = Stage(File(0, "Tool/setup.exe", 0));
        Directory.CreateDirectory(Path.Combine(root, "Software", "Tool"));
        await System.IO.File.WriteAllTextAsync(Path.Combine(root, "Software", "Tool", "setup.exe"), "something else entirely");

        (await library.PromoteAsync("Software/Tool", Staging, files)).IsValid.Should().BeFalse();
    }

    [Test]
    public async Task quarantine_moves_the_files_out_of_staging_and_writes_the_reasons()
    {
        var id = SoftwareDownloadId.Next();
        var files = Stage(File(0, "Tool/setup.exe", 0));

        (await library.QuarantineAsync(id, Staging, files, ["ClamAV vond Eicar-Test-Signature"])).IsValid.Should().BeTrue();

        var folder = library.QuarantineFolder(id);
        System.IO.File.Exists(Path.Combine(Staging, "Tool", "setup.exe")).Should().BeFalse();
        System.IO.File.Exists(Path.Combine(folder, "Tool", "setup.exe")).Should().BeTrue();
        (await System.IO.File.ReadAllTextAsync(Path.Combine(folder, NfsHardlinkSoftwareLibrary.ReasonsFile))).Should().Contain("Eicar");

        (await library.PurgeAsync(id)).IsValid.Should().BeTrue();
        Directory.Exists(folder).Should().BeFalse();
    }

    [Test]
    public async Task probing_reads_the_magic_bytes()
    {
        Directory.CreateDirectory(Path.Combine(Staging, "Tool"));
        await System.IO.File.WriteAllBytesAsync(Path.Combine(Staging, "Tool", "setup.exe"), [0x4D, 0x5A, 0x90, 0x00]);

        (await library.ProbeAsync(Staging, File(0, "Tool/setup.exe", 4))).Value.Should().Be(FileKind.Executable);
    }

    /// <summary>Writes each file into staging with its own path as content.</summary>
    private FileEntry[] Stage(params FileEntry[] files)
    {
        foreach (var file in files)
        {
            var path = Path.Combine(Staging, file.Path);
            Directory.CreateDirectory(Path.GetFullPath(Path.Combine(path, "..")));
            System.IO.File.WriteAllText(path, file.Path);
        }

        return files;
    }
}
