namespace GpuStick.Core.Test;

/// <summary>The copy of a project on the second PC, in a folder that is removed after each test.</summary>
public sealed class Copy_specs
{
    private static readonly long Then = new DateTime(2026, 12, 30, 12, 00, 00, DateTimeKind.Utc).Ticks;

    private string home = string.Empty;

    [SetUp]
    public void Make() => home = Directory.CreateTempSubdirectory("gpustick-").FullName;

    [TearDown]
    public void Remove() => Directory.Delete(home, recursive: true);

    [Test]
    public void needs_everything_the_first_time() => Sync("a.txt", "src/b.txt").Should().Equal("a.txt", "src/b.txt");

    [Test]
    public void needs_only_what_is_new_or_different_after_that()
    {
        Sync("a.txt", "b.txt", "c.txt");

        // Somebody changes b there, and c is saved again here.
        System.IO.File.WriteAllText(In("b.txt"), "other");
        SentFile[] files = [File("a.txt"), File("b.txt"), File("c.txt") with { Time = Then + 1 }, File("d.txt")];
        new Copy(In()).Prepare(files).Should().Equal(1, 2, 3);
    }

    [Test]
    public void removes_what_is_gone_and_leaves_the_rest()
    {
        Sync("a.txt", "old/deep/b.txt", "src/c.txt");
        Directory.CreateDirectory(In("build"));
        System.IO.File.WriteAllText(In("build", "result.txt"), "made there");

        Sync("a.txt");

        Directory.GetFileSystemEntries(In()).Should().BeEquivalentTo(In("a.txt"), In("build"));
        System.IO.File.Exists(In("build", "result.txt")).Should().BeTrue();
    }

    [Test]
    public void still_knows_its_files_when_the_copying_stopped_halfway()
    {
        var copy = new Copy(In());
        copy.Prepare([File("a.txt"), File("b.txt")]);
        Write(copy, File("a.txt"));

        Sync("b.txt").Should().Equal("b.txt");
        System.IO.File.Exists(In("a.txt")).Should().BeFalse();
    }

    [Test]
    public void writes_over_a_file_that_is_read_only()
    {
        Sync("a.txt");
        System.IO.File.SetAttributes(In("a.txt"), FileAttributes.ReadOnly);

        Write(new Copy(In()), File("a.txt"));
        System.IO.File.SetAttributes(In("a.txt"), FileAttributes.ReadOnly);
        Sync().Should().BeEmpty();
    }

    [TestCase("../a.txt")]
    [TestCase(@"C:\a.txt")]
    [TestCase("../project2/a.txt")]
    public void never_leaves_its_folder(string path)
        => new Copy(In()).Invoking(c => c.Prepare([File(path)])).Should().Throw<InvalidDataException>();

    private IEnumerable<string> Sync(params string[] paths)
    {
        var copy = new Copy(In());
        var files = Array.ConvertAll(paths, File);
        var needed = copy.Prepare(files);
        foreach (var number in needed)
        {
            Write(copy, files[number]);
        }

        copy.Complete(files);
        return needed.Select(n => paths[n]);
    }

    private static void Write(Copy copy, SentFile file)
    {
        using (var stream = copy.Create(file))
        {
            stream.Write("text"u8);
        }

        copy.Finish(file);
    }

    private static SentFile File(string path) => new(path, 4, Then);

    private string In(params string[] path) => Path.Combine([home, "project", .. path]);
}
