namespace GpuStick.Core.Test;

public sealed class SecondPcStore_specs
{
    private string folder = string.Empty;

    [SetUp]
    public void CreateFolder()
    {
        folder = Path.Combine(Path.GetTempPath(), "gpustick-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
    }

    [TearDown]
    public void RemoveFolder() => Directory.Delete(folder, recursive: true);

    [Test]
    public void there_is_none_without_a_file()
    {
        var store = new SecondPcStore(folder);

        store.Exists.Should().BeFalse();
        store.Load().IsValid.Should().BeFalse();
    }

    [Test]
    public void reads_the_second_pc()
    {
        Write("""{ "Address": "other-pc", "Account": "tests", "Key": "C:\\Users\\Me\\.ssh\\id" }""");
        var store = new SecondPcStore(folder);

        store.Exists.Should().BeTrue();
        store.Load().Value.Should().Be(new SecondPc { Address = "other-pc", Account = "tests", Key = @"C:\Users\Me\.ssh\id" });
    }

    [TestCase("")]
    [TestCase("null")]
    [TestCase("{ not json")]
    [TestCase("""{ "Address": "other-pc", "Account": "tests" }""")]
    [TestCase("""{ "Address": " ", "Account": "tests", "Key": "id" }""")]
    [TestCase("""{ "Address": null, "Account": "tests", "Key": "id" }""")]
    public void says_so_when_the_file_is_damaged_or_incomplete(string content)
    {
        Write(content);

        var pc = new SecondPcStore(folder).Load();

        pc.IsValid.Should().BeFalse();
        pc.Messages.Should().ContainSingle().Which.Message.Should().Contain("pc.json");
    }

    private void Write(string content) => File.WriteAllText(Path.Combine(folder, "pc.json"), content);
}
