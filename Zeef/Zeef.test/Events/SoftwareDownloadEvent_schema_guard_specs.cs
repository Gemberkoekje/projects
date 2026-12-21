using System.Reflection;

namespace Zeef.test.Events;

/// <summary>
/// Download streams are kept, so an event may only be added, never renamed, removed or changed.
/// Changing one fails this spec; add a new event instead and append it to the list.
/// </summary>
public sealed class SoftwareDownloadEvent_schema_guard_specs
{
    private static readonly string[] Frozen =
    [
        "Cancelled(When:DateTime)",
        "DownloadCompleted(SavePath:String, When:DateTime)",
        "DownloadStarted(When:DateTime)",
        "MetadataInspected(Accepted:Boolean, Deselected:IReadOnlyList`1, Files:IReadOnlyList`1, Reasons:IReadOnlyList`1, When:DateTime)",
        "MetadataNotReceived(When:DateTime)",
        "Promoted(LibraryPath:String, When:DateTime)",
        "Purged(When:DateTime)",
        "Quarantined(Reasons:IReadOnlyList`1, Releasable:Boolean, Results:IReadOnlyList`1, When:DateTime)",
        "ReleaseChosen(Category:Category, Query:String, Release:Release, Score:Int32, ScoreLines:IReadOnlyList`1, When:DateTime)",
        "ReleasedFromQuarantine(When:DateTime)",
        "Scanned(Results:IReadOnlyList`1, When:DateTime)",
        "SeedingFinished(When:DateTime)",
        "TorrentAdded(InfoHash:String, When:DateTime)",
    ];

    [Test]
    public void no_event_was_changed_or_removed()
    {
        var fingerprints = typeof(SoftwareDownloadEvent).Assembly.GetTypes()
            .Where(t => t.IsSubclassOf(typeof(SoftwareDownloadEvent)) && !t.IsAbstract)
            .Select(Fingerprint)
            .Order(StringComparer.Ordinal);

        fingerprints.Should().Equal(Frozen);
    }

    [Test]
    public void every_event_is_registered_with_marten()
    {
        var registered = Zeef.infrastructure.MartenDb.MartenSetup.EventTypes;
        var events = typeof(SoftwareDownloadEvent).Assembly.GetTypes().Where(t => t.IsSubclassOf(typeof(SoftwareDownloadEvent)) && !t.IsAbstract);

        registered.Should().BeEquivalentTo(events);
    }

    private static string Fingerprint(Type type)
    {
        var fields = type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.CanWrite)
            .OrderBy(p => p.Name, StringComparer.Ordinal)
            .Select(p => $"{p.Name}:{p.PropertyType.Name}");

        return $"{type.Name}({string.Join(", ", fields)})";
    }
}
