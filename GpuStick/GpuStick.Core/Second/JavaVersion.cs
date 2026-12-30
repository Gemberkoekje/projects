using System.Globalization;
using System.Text.RegularExpressions;

namespace GpuStick.Core.Second;

/// <summary>
/// Finds which Java is in a folder. Both PCs have the same main versions, but not the same builds of it, and not in the same
/// folders.
/// </summary>
public static partial class JavaVersion
{
    /// <summary>Reads the main version of a Java.</summary>
    /// <param name="home">Its folder, as in JAVA_HOME.</param>
    /// <returns>The version, such as 21; 0 when there is no Java, or it doesn't say.</returns>
    public static int Of(string home)
    {
        try
        {
            return Read(File.ReadAllText(Path.Combine(home, "release")));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return 0;
        }
    }

    /// <summary>Finds the main version in the text of the file "release" that each Java has.</summary>
    /// <param name="release">The text.</param>
    /// <returns>The version, such as 21; 0 when it isn't there.</returns>
    public static int Read(string release)
        => VersionPattern().Match(release) is { Success: true } match ? int.Parse(match.Groups["main"].Value, CultureInfo.InvariantCulture) : 0;

    /// <summary>Until 8, the version was written as 1.8.</summary>
    [GeneratedRegex("""^JAVA_VERSION="(1\.)?(?<main>[0-9]{1,3})""", RegexOptions.ExplicitCapture | RegexOptions.Multiline, 1000)]
    private static partial Regex VersionPattern();
}
