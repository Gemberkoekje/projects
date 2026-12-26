namespace GpuStick.Core.Test;

public sealed class SwitchStore_specs
{
    private static readonly DateTimeOffset Noon = new(2026, 12, 26, 12, 00, 00, TimeSpan.FromHours(1));

    private string folder = string.Empty;

    [SetUp]
    public void CreateFolderName() => folder = Path.Combine(Path.GetTempPath(), "gpustick-test-" + Guid.NewGuid().ToString("N"));

    [TearDown]
    public void RemoveFolder()
    {
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Test]
    public void is_off_the_first_time() => new SwitchStore(folder).Load(Noon).Should().Be(Switch(false, Noon));

    [Test]
    public void gives_back_what_was_saved()
    {
        var on = Switch(true, Noon);

        new SwitchStore(folder).Save(on).IsValid.Should().BeTrue();

        new SwitchStore(folder).Load(Noon.AddHours(3)).Should().Be(on);
    }

    [TestCase("")]
    [TestCase("null")]
    [TestCase("{ not json")]
    public void counts_as_on_when_the_file_is_damaged(string content)
    {
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "switch.json"), content);

        new SwitchStore(folder).Load(Noon).Should().Be(Switch(true, Noon));
    }

    [Test]
    public void says_so_when_it_cannot_save()
    {
        // A file where the folder should be.
        File.WriteAllText(folder, string.Empty);
        try
        {
            new SwitchStore(folder).Save(Switch(true, Noon)).IsValid.Should().BeFalse();
        }
        finally
        {
            File.Delete(folder);
        }
    }

    private static GpuSwitch Switch(bool on, DateTimeOffset since) => new() { IsOn = on, Since = since };
}
