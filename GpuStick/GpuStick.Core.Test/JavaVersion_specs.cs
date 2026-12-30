namespace GpuStick.Core.Test;

public sealed class JavaVersion_specs
{
    [TestCase("IMPLEMENTOR=\"Eclipse Adoptium\"\nJAVA_VERSION=\"21.0.13.1\"\nLIBC=\"default\"", 21)]
    [TestCase("JAVA_VERSION=\"25\"\r\n", 25)]
    [TestCase("JAVA_VERSION=\"1.8.0_402\"", 8)]
    [TestCase("JAVA_RUNTIME_VERSION=\"21\"", 0)]
    [TestCase("", 0)]
    public void reads_the_main_version(string release, int expected) => JavaVersion.Read(release).Should().Be(expected);

    [TestCase(@"C:\no\such\folder")]
    [TestCase("")]
    public void finds_none_where_there_is_none(string home) => JavaVersion.Of(home).Should().Be(0);
}
