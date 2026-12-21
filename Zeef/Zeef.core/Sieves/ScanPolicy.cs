namespace Zeef.core.Sieves;

/// <summary>
/// Sieve 4 of the software path (DESIGN.md 4.4): judges a finished download from what ClamAV said
/// about each file. Not adjustable on the Regels page.
/// </summary>
public static class ScanPolicy
{
    /// <summary>Judges the scan of a whole download.</summary>
    /// <param name="scans">One entry per wanted file.</param>
    /// <returns>Clean, or the reasons for quarantine and whether it may be released by hand.</returns>
    public static ScanVerdict Judge(IReadOnlyCollection<FileScan> scans)
    {
        ArgumentNullException.ThrowIfNull(scans);

        if (scans.Count == 0)
        {
            return new ScanVerdict { Clean = false, Releasable = false, Reasons = ["Er is niets gescand."] };
        }

        var withPasswordFile = scans.Any(s => FileListScreen.IsPasswordLure(Name(s.Path)));
        var reasons = new List<string>();
        var infected = false;

        foreach (var scan in scans)
        {
            switch (scan.Outcome)
            {
                case ScanOutcome.Clean:
                    break;

                case ScanOutcome.Infected:
                    infected = true;
                    reasons.Add($"ClamAV vond {scan.Signature} in {scan.Path}");
                    break;

                case ScanOutcome.Encrypted when withPasswordFile:
                    reasons.Add($"Versleuteld, met een wachtwoordbestand erbij: {scan.Path}");
                    break;

                default:
                    // Unscannable, encrypted or never scanned: only plain data may pass unseen.
                    if (!MagicBytes.IsInert(scan.Kind))
                    {
                        reasons.Add($"Niet te scannen ({Describe(scan)}): {scan.Path}");
                    }

                    break;
            }
        }

        return new ScanVerdict { Clean = reasons.Count == 0, Releasable = !infected, Reasons = reasons };
    }

    private static string Describe(FileScan scan)
    {
        var why = scan.Outcome switch
        {
            ScanOutcome.Encrypted => "versleuteld",
            ScanOutcome.Unscannable => $"{ByteSize.Format(scan.Size)}, boven de grens van ClamAV",
            _ => "niet gescand",
        };

        return scan.Kind switch
        {
            FileKind.Executable => $"programma, {why}",
            FileKind.Script => $"script, {why}",
            FileKind.Archive => $"archief, {why}",
            FileKind.Installer => $"installatiebestand, {why}",
            FileKind.DiscImage => $"schijfkopie, {why}",
            FileKind.Document => $"document, {why}",
            _ => why,
        };
    }

    private static string Name(string path) => path[(path.LastIndexOf('/') + 1)..];
}
