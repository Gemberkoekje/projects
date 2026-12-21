using System.Text;

namespace Zeef.test.Sieves;

public sealed class MagicBytes_specs
{
    [TestCase(new byte[] { 0x4D, 0x5A, 0x90, 0x00 }, FileKind.Executable)]
    [TestCase(new byte[] { 0x7F, 0x45, 0x4C, 0x46, 0x02 }, FileKind.Executable)]
    [TestCase(new byte[] { 0x50, 0x4B, 0x03, 0x04 }, FileKind.Archive)]
    [TestCase(new byte[] { 0x52, 0x61, 0x72, 0x21, 0x1A, 0x07, 0x01 }, FileKind.Archive)]
    [TestCase(new byte[] { 0x37, 0x7A, 0xBC, 0xAF, 0x27, 0x1C }, FileKind.Archive)]
    [TestCase(new byte[] { 0x1F, 0x8B, 0x08 }, FileKind.Archive)]
    [TestCase(new byte[] { 0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1 }, FileKind.Installer)]
    [TestCase(new byte[] { 0x25, 0x50, 0x44, 0x46, 0x2D }, FileKind.Document)]
    [TestCase(new byte[] { 0x1A, 0x45, 0xDF, 0xA3 }, FileKind.Matroska)]
    [TestCase(new byte[] { 0x00, 0x00, 0x00, 0x20, 0x66, 0x74, 0x79, 0x70 }, FileKind.Mp4)]
    [TestCase(new byte[] { 0x23, 0x21, 0x2F, 0x62 }, FileKind.Script)]
    [TestCase(new byte[] { 0x00, 0x01, 0x02, 0x03 }, FileKind.PlainData)]
    [TestCase(new byte[0], FileKind.PlainData)]
    public void classifies_by_the_first_bytes(byte[] head, FileKind kind)
    {
        MagicBytes.Classify(head).Should().Be(kind);
    }

    [Test]
    public void an_avi_is_riff_with_avi_at_offset_eight()
    {
        MagicBytes.Classify(Encoding.ASCII.GetBytes("RIFF\0\0\0\0AVI LIST")).Should().Be(FileKind.Avi);
        MagicBytes.Classify(Encoding.ASCII.GetBytes("RIFF\0\0\0\0WAVEfmt ")).Should().Be(FileKind.PlainData);
    }

    [Test]
    public void an_iso_has_cd001_at_0x8001()
    {
        var head = new byte[MagicBytes.HeadLength];
        Encoding.ASCII.GetBytes("CD001").CopyTo(head, 0x8001);

        MagicBytes.Classify(head).Should().Be(FileKind.DiscImage);
    }

    [TestCase(FileKind.PlainData, true)]
    [TestCase(FileKind.Matroska, true)]
    [TestCase(FileKind.Executable, false)]
    [TestCase(FileKind.Archive, false)]
    [TestCase(FileKind.DiscImage, false)]
    public void only_data_and_video_may_stay_unscanned(FileKind kind, bool inert)
    {
        MagicBytes.IsInert(kind).Should().Be(inert);
    }
}
