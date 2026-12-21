namespace Zeef.test.Sieves;

public sealed class ScanPolicy_specs
{
    [Test]
    public void clean_files_pass()
    {
        var verdict = ScanPolicy.Judge([Scan("setup.exe", FileKind.Executable, ScanOutcome.Clean), Scan("data.bin", FileKind.PlainData, ScanOutcome.Clean)]);

        verdict.Clean.Should().BeTrue();
        verdict.Reasons.Should().BeEmpty();
    }

    [Test]
    public void a_clamav_hit_quarantines_for_good()
    {
        var verdict = ScanPolicy.Judge([Scan("setup.exe", FileKind.Executable, ScanOutcome.Infected, "Win.Trojan.Agent-1")]);

        verdict.Clean.Should().BeFalse();
        verdict.Releasable.Should().BeFalse();
        verdict.Reasons.Should().ContainSingle(r => r.Contains("Win.Trojan.Agent-1", StringComparison.Ordinal));
    }

    [Test]
    public void an_unscannable_big_data_file_passes_on_its_magic_bytes()
    {
        ScanPolicy.Judge([Scan("data01.bin", FileKind.PlainData, ScanOutcome.Unscannable)]).Clean.Should().BeTrue();
    }

    [TestCase(FileKind.Executable)]
    [TestCase(FileKind.Archive)]
    [TestCase(FileKind.DiscImage)]
    [TestCase(FileKind.Installer)]
    public void an_unscannable_program_or_container_is_quarantined_but_releasable(FileKind kind)
    {
        var verdict = ScanPolicy.Judge([Scan("big", kind, ScanOutcome.Unscannable)]);

        verdict.Clean.Should().BeFalse();
        verdict.Releasable.Should().BeTrue();
    }

    [Test]
    public void an_encrypted_archive_with_a_password_file_is_quarantined()
    {
        var verdict = ScanPolicy.Judge([Scan("data.rar", FileKind.Archive, ScanOutcome.Encrypted), Scan("password.txt", FileKind.PlainData, ScanOutcome.Clean)]);

        verdict.Clean.Should().BeFalse();
        verdict.Reasons.Should().ContainSingle(r => r.Contains("wachtwoordbestand", StringComparison.Ordinal));
    }

    [Test]
    public void an_encrypted_archive_alone_is_unscannable()
    {
        var verdict = ScanPolicy.Judge([Scan("data.zip", FileKind.Archive, ScanOutcome.Encrypted)]);

        verdict.Clean.Should().BeFalse();
        verdict.Reasons.Should().ContainSingle(r => r.Contains("versleuteld", StringComparison.Ordinal));
    }

    [Test]
    public void a_file_that_was_never_scanned_counts_as_unscannable()
    {
        ScanPolicy.Judge([Scan("setup.exe", FileKind.Executable, ScanOutcome.None)]).Clean.Should().BeFalse();
    }

    [Test]
    public void nothing_scanned_is_not_clean()
    {
        ScanPolicy.Judge([]).Clean.Should().BeFalse();
    }

    private static FileScan Scan(string path, FileKind kind, ScanOutcome outcome, string signature = "")
        => new() { Path = $"Release/{path}", Size = 1 << 30, Kind = kind, Outcome = outcome, Signature = signature };
}
