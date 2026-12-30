namespace GpuStick.Core.Test;

public sealed class PathMap_specs
{
    [TestCase(@"C:\work\app\x.txt", @"D:\copy\x.txt")]
    [TestCase("C:/work/app/x.txt", "D:/copy/x.txt")]
    [TestCase(@"c:\WORK\App", @"D:\copy")]
    [TestCase("-Dfile=C:/work/app/x.txt", "-Dfile=D:/copy/x.txt")]
    [TestCase("-Da=C:/work/app/a -Db=C:/scratch/one.gradle", "-Da=D:/copy/a -Db=D:/with/1/one.gradle")]
    [TestCase("\"C:/work/app\";C:/work/app/b", "\"D:/copy\";D:/copy/b")]
    [TestCase(@"C:\work\app2\x", @"C:\work\app2\x")]
    [TestCase(@"C:\work\app.old\x", @"C:\work\app.old\x")]
    [TestCase(":1.21.1:runTests", ":1.21.1:runTests")]
    [TestCase("https://example.org/C", "https://example.org/C")]
    public void changes_the_paths_that_go_along(string text, string expected) => Map().Map(text).Should().Be(expected);

    [Test]
    public void takes_the_folder_that_is_the_closest()
    {
        var map = Map();
        map.Add(@"C:\work\app\ignored\packs", @"D:\with\2\packs");

        map.Map("C:/work/app/ignored/packs/a.zip").Should().Be("D:/with/2/packs/a.zip");
        map.Map("C:/work/app/ignored/b.zip").Should().Be("D:/copy/ignored/b.zip");
    }

    [TestCase("C:/work/app/x")]
    [TestCase("-I C:/scratch/one.gradle")]
    [TestCase("./gradlew")]
    [TestCase("a..b")]
    [TestCase(":1.21.1:runTests")]
    [TestCase("https://example.org/x")]
    public void misses_nothing(string text) => Map().Missing(text).Should().BeEmpty();

    [TestCase("C:/scratch/two.gradle", "C:/scratch/two.gradle")]
    [TestCase("-Dx=C:/work/app/x -Dy=C:/other/y", "C:/other/y")]
    [TestCase("-Dx=C:/other/y -Dy=1", "C:/other/y")]
    [TestCase("C:/other files/y", "C:/other files/y")]
    [TestCase("file:///C:/other/y", "C:/other/y")]
    [TestCase("../one.gradle", "../one.gradle")]
    [TestCase(@"-Dx=..\out", @"..\out")]
    [TestCase("..", "..")]
    public void finds_what_does_not_go_along(string text, string expected) => Map().Missing(text).Should().Equal(expected);

    private static PathMap Map()
    {
        var map = new PathMap();
        map.Add(@"C:\work\app\", @"D:\copy");
        map.Add(@"C:\scratch\one.gradle", @"D:\with\1\one.gradle");
        return map;
    }
}
