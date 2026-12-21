using static Zeef.test.TestHelpers.Fixtures;

namespace Zeef.test.Sieves;

public sealed class LibraryLayout_specs
{
    [Test]
    public void software_and_games_get_their_own_folders()
    {
        LibraryLayout.ReleaseFolder(Category.Software, "Tool v2.1").Should().Be("Software/Tool v2.1");
        LibraryLayout.ReleaseFolder(Category.Games, "Some Game").Should().Be("Games/Some Game");
    }

    [Test]
    public void a_release_name_is_made_safe_for_a_folder()
    {
        LibraryLayout.ReleaseFolder(Category.Software, "Tool: v2/x64 <final>?.").Should().Be("Software/Tool v2 x64 final");
        LibraryLayout.ReleaseFolder(Category.Software, "../..").Should().Be("Software/Zonder naam");
    }

    [Test]
    public void one_shared_top_folder_is_dropped()
    {
        LibraryLayout.Targets([File(0, "Tool/setup.exe", 1), File(1, "Tool/data/a.bin", 1)])
            .Select(t => t.Target).Should().Equal("setup.exe", "data/a.bin");
    }

    [Test]
    public void loose_files_keep_their_paths()
    {
        LibraryLayout.Targets([File(0, "debian.iso", 1)]).Single().Target.Should().Be("debian.iso");
        LibraryLayout.Targets([File(0, "A/x", 1), File(1, "B/y", 1)]).Select(t => t.Target).Should().Equal("A/x", "B/y");
    }
}
