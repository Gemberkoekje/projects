namespace GpuStick.Core.Test;

public sealed class NotMeStore_specs
{
    private string folder = string.Empty;

    [SetUp]
    public void CreateFolder() => folder = Directory.CreateTempSubdirectory("gpustick-test-").FullName;

    [TearDown]
    public void RemoveFolder() => Directory.Delete(folder, recursive: true);

    [Test]
    public void starts_empty() => new NotMeStore(folder).Load().Should().BeEmpty();

    [Test]
    public void gives_back_what_was_saved()
    {
        new NotMeStore(folder).Save(["Krita", "Blender"]).IsValid.Should().BeTrue();

        new NotMeStore(folder).Load().Should().Equal("Krita", "Blender");
    }

    [Test]
    public void is_empty_when_the_file_is_damaged()
    {
        File.WriteAllText(Path.Combine(folder, "not-me.json"), "[ \"Krita\"");

        new NotMeStore(folder).Load().Should().BeEmpty();
    }
}
