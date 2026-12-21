using static Zeef.test.TestHelpers.Fixtures;

namespace Zeef.test.Sieves;

public sealed class FileListScreen_specs
{
    [Test]
    public void an_installer_with_its_data_is_accepted()
    {
        var verdict = FileListScreen.Inspect([File(0, "Tool v2/setup.exe", 80 << 20), File(1, "Tool v2/data.bin", 900 << 20), File(2, "Tool v2/readme.txt", 2_000)], 980L << 20);

        verdict.Accepted.Should().BeTrue();
        verdict.Deselected.Should().BeEmpty();
    }

    [Test]
    public void a_disc_image_and_an_archive_are_allowed_here()
    {
        FileListScreen.Inspect([File(0, "debian-13.2.0-amd64-DVD-1.iso", 4L << 30), File(1, "extras.7z", 10 << 20)], 0).Accepted.Should().BeTrue();
    }

    [TestCase("Tool/Start.lnk")]
    [TestCase("Tool/run.vbs")]
    [TestCase("Tool/install.js")]
    [TestCase("Tool/fix.reg")]
    [TestCase("Tool/screensaver.scr")]
    [TestCase("Tool/help.hta")]
    public void a_shortcut_or_script_that_installers_do_not_ship_rejects_the_torrent(string path)
    {
        var verdict = FileListScreen.Inspect([File(0, "Tool/setup.exe", 1000), File(1, path, 10)], 0);

        verdict.Accepted.Should().BeFalse();
        verdict.Reasons.Should().ContainSingle(r => r.Contains(path, StringComparison.Ordinal));
    }

    [TestCase("setup.pdf.exe")]
    [TestCase("game.iso   .exe")]
    [TestCase("movie.mkv.scr")]
    [TestCase("photo.jpg .exe")]
    [TestCase("invoice\u202Efdp.exe")]
    public void a_program_behind_a_second_extension_is_rejected(string name)
    {
        FileListScreen.Inspect([File(0, $"Release/{name}", 1000)], 0).Accepted.Should().BeFalse();
    }

    [TestCase("setup.exe")]
    [TestCase("Tool.v2.1.exe")]
    [TestCase("Tool 2024 x64.msi")]
    public void a_program_with_dots_in_its_version_is_not_a_disguise(string name)
    {
        FileListScreen.Inspect([File(0, $"Release/{name}", 1000)], 0).Accepted.Should().BeTrue();
    }

    [TestCase("password.txt")]
    [TestCase("PASSWORD for archive.txt")]
    [TestCase("How to unlock.txt")]
    [TestCase("wachtwoord.txt")]
    public void a_password_lure_is_rejected(string name)
    {
        FileListScreen.Inspect([File(0, "Release/data.rar", 1000), File(1, $"Release/{name}", 10)], 0).Accepted.Should().BeFalse();
    }

    [Test]
    public void a_file_list_more_than_ten_percent_off_the_listing_is_rejected()
    {
        // The tiny "downloader" passing as a big game.
        var verdict = FileListScreen.Inspect([File(0, "Big Game Setup.exe", 2 << 20)], 40L << 30);

        verdict.Accepted.Should().BeFalse();
        verdict.Reasons.Should().ContainSingle(r => r.Contains("de indexer zei", StringComparison.Ordinal));
    }

    [Test]
    public void a_file_list_within_ten_percent_is_fine()
    {
        FileListScreen.Inspect([File(0, "Tool/setup.exe", 95)], 100).Accepted.Should().BeTrue();
    }

    [Test]
    public void ad_files_are_deselected_not_rejected()
    {
        var verdict = FileListScreen.Inspect(
            [
                File(0, "Tool/setup.exe", 1000),
                File(1, "Tool/Visit our site.url", 1),
                File(2, "Tool/Downloaded from torrentsite.to.txt", 1),
                File(3, "Tool/promo www.fastdl.xyz.mp4", 1),
                File(4, "Tool/readme.txt", 1),
            ],
            0);

        verdict.Accepted.Should().BeTrue();
        verdict.Deselected.Should().Equal(1, 2, 3);
    }

    [Test]
    public void a_torrent_of_nothing_but_ads_is_rejected()
    {
        FileListScreen.Inspect([File(0, "Visit us.url", 1)], 0).Accepted.Should().BeFalse();
    }

    [Test]
    public void an_empty_torrent_is_rejected()
    {
        FileListScreen.Inspect([], 0).Accepted.Should().BeFalse();
    }
}
