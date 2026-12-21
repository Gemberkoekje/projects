namespace Zeef.core.Enums;

/// <summary>What a file is by its first bytes, whatever its name says (see <see cref="Sieves.MagicBytes"/>).</summary>
public enum FileKind
{
    /// <summary>Not looked at.</summary>
    None = 0,

    /// <summary>No known signature: media, text, game data. Safe to keep unscanned.</summary>
    PlainData = 1,

    /// <summary>A Windows (PE, <c>MZ</c>) or Linux (ELF) program.</summary>
    Executable = 2,

    /// <summary>A script with a <c>#!</c> line.</summary>
    Script = 3,

    /// <summary>ZIP, RAR, 7-Zip, gzip, bzip2, xz or a cabinet.</summary>
    Archive = 4,

    /// <summary>An OLE compound file: an <c>.msi</c> installer, or an old Office document.</summary>
    Installer = 5,

    /// <summary>An ISO 9660 disc image.</summary>
    DiscImage = 6,

    /// <summary>A PDF, which can carry scripts.</summary>
    Document = 7,

    /// <summary>A Matroska (MKV/WebM) video.</summary>
    Matroska = 8,

    /// <summary>An MP4/MOV video (<c>ftyp</c> at offset 4).</summary>
    Mp4 = 9,

    /// <summary>An AVI video (<c>RIFF....AVI </c>).</summary>
    Avi = 10,
}
