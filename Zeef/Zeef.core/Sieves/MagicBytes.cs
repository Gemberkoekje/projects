namespace Zeef.core.Sieves;

/// <summary>
/// What a file is by its first bytes, whatever its name says. Sieve 4 uses it for files ClamAV
/// can't scan; the import verifier uses it to catch a "film.mkv" that is a program.
/// </summary>
public static class MagicBytes
{
    /// <summary>
    /// How many bytes from the start of a file <see cref="Classify"/> needs: an ISO 9660 disc image
    /// has its signature at 0x8001.
    /// </summary>
    public const int HeadLength = 0x8006;

    private const int IsoSignatureOffset = 0x8001;

    /// <summary>Classifies a file by its head.</summary>
    /// <param name="head">The first bytes of the file; up to <see cref="HeadLength"/>, fewer for a small file.</param>
    /// <returns>What the file is.</returns>
    public static FileKind Classify(ReadOnlySpan<byte> head)
    {
        if (StartsWith(head, "MZ"u8) || StartsWith(head, [0x7F, (byte)'E', (byte)'L', (byte)'F']))
        {
            return FileKind.Executable;
        }

        if (StartsWith(head, "#!"u8))
        {
            return FileKind.Script;
        }

        if (IsArchive(head))
        {
            return FileKind.Archive;
        }

        if (StartsWith(head, [0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1]))
        {
            return FileKind.Installer;
        }

        if (StartsWith(head, "%PDF"u8))
        {
            return FileKind.Document;
        }

        if (StartsWith(head, [0x1A, 0x45, 0xDF, 0xA3]))
        {
            return FileKind.Matroska;
        }

        if (head.Length >= 8 && head[4..8].SequenceEqual("ftyp"u8))
        {
            return FileKind.Mp4;
        }

        if (StartsWith(head, "RIFF"u8) && head.Length >= 12 && head[8..12].SequenceEqual("AVI "u8))
        {
            return FileKind.Avi;
        }

        if (head.Length >= IsoSignatureOffset + 5 && head.Slice(IsoSignatureOffset, 5).SequenceEqual("CD001"u8))
        {
            return FileKind.DiscImage;
        }

        return FileKind.PlainData;
    }

    /// <summary>Whether a kind of file may stay in the library unscanned: only plain data and video.</summary>
    /// <param name="kind">What the file is.</param>
    /// <returns>True when its content can't run anything.</returns>
    public static bool IsInert(FileKind kind) => kind is FileKind.PlainData or FileKind.Matroska or FileKind.Mp4 or FileKind.Avi;

    private static bool IsArchive(ReadOnlySpan<byte> head)
        => StartsWith(head, [(byte)'P', (byte)'K', 0x03, 0x04])
            || StartsWith(head, "Rar!\x1A\x07"u8)
            || StartsWith(head, [(byte)'7', (byte)'z', 0xBC, 0xAF, 0x27, 0x1C])
            || StartsWith(head, [0x1F, 0x8B])
            || StartsWith(head, "BZh"u8)
            || StartsWith(head, [0xFD, (byte)'7', (byte)'z', (byte)'X', (byte)'Z', 0x00])
            || StartsWith(head, "MSCF"u8);

    private static bool StartsWith(ReadOnlySpan<byte> head, ReadOnlySpan<byte> signature) => head.StartsWith(signature);
}
