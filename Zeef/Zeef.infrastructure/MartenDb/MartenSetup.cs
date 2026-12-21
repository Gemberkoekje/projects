using JasperFx;
using Marten;
using Weasel.Core;
using Zeef.core.Events;
using Zeef.infrastructure.Adapters.DataProtection;

namespace Zeef.infrastructure.MartenDb;

/// <summary>How Zeef uses Marten, in one place: the event store for software downloads, and a few documents.</summary>
public static class MartenSetup
{
    /// <summary>
    /// Every event of a software download, registered up front so Marten can read a stream before it
    /// has written that event itself.
    /// </summary>
    internal static readonly Type[] EventTypes =
    [
        typeof(ReleaseChosen),
        typeof(TorrentAdded),
        typeof(MetadataInspected),
        typeof(MetadataNotReceived),
        typeof(DownloadStarted),
        typeof(DownloadCompleted),
        typeof(Scanned),
        typeof(Quarantined),
        typeof(ReleasedFromQuarantine),
        typeof(Promoted),
        typeof(SeedingFinished),
        typeof(Cancelled),
        typeof(Purged),
    ];

    /// <summary>Applies Zeef's Marten set-up.</summary>
    /// <param name="options">The options to fill in.</param>
    /// <param name="connectionString">The PostgreSQL connection string.</param>
    public static void Configure(StoreOptions options, string connectionString)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        options.Connection(connectionString);
        options.AutoCreateSchemaObjects = AutoCreate.CreateOrUpdate;

        // Enums by name: the streams are kept, and an integer would silently change meaning the day
        // somebody inserts a member.
        options.UseSystemTextJsonForSerialization(EnumStorage.AsString);

        options.Events.AddEventTypes(EventTypes);

        options.Schema.For<DownloadOverview>().Identity(x => x.Id).Index(x => x.NeedsWorker).Index(x => x.State);
        options.Schema.For<SoftwareSearch>().Identity(x => x.Id).Index(x => x.When);
        options.Schema.For<RuleSetDocument>().Identity(x => x.Id);
        options.Schema.For<DataProtectionKey>().Identity(x => x.Id);
    }
}
