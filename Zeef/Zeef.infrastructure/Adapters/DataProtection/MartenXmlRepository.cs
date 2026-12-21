using Marten;
using Microsoft.AspNetCore.DataProtection.Repositories;
using System.Diagnostics.CodeAnalysis;
using System.Xml.Linq;

namespace Zeef.infrastructure.Adapters.DataProtection;

/// <summary>One data-protection key, as XML.</summary>
public sealed record DataProtectionKey
{
    /// <summary>The key's friendly name, e.g. <c>key-1b2c…</c>.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>The key element as ASP.NET Core wrote it.</summary>
    public string Xml { get; init; } = string.Empty;
}

/// <summary>
/// Keeps the data-protection key ring in PostgreSQL, as Kluskat does. Without a persisted ring every
/// deploy hands out fresh keys, and the year-long sign-in cookie stops validating.
/// </summary>
/// <remarks>
/// The keys are stored unencrypted: whoever can read the database can forge a sign-in cookie. The
/// database sits behind the cluster network and Zeef is LAN-only, so that is an accepted trade-off.
/// </remarks>
public sealed class MartenXmlRepository(IDocumentStore store) : IXmlRepository
{
    private readonly IDocumentStore store = store ?? throw new ArgumentNullException(nameof(store));

    /// <inheritdoc />
    [SuppressMessage("Major Code Smell", "S4462:Calls to \"async\" methods should not be blocking", Justification = "IXmlRepository is synchronous by contract; ASP.NET Core reads the ring once and caches it.")]
    public IReadOnlyCollection<XElement> GetAllElements()
    {
        using var session = store.QuerySession();
        var keys = session.Query<DataProtectionKey>().ToListAsync().GetAwaiter().GetResult();
        return [.. keys.Select(k => XElement.Parse(k.Xml))];
    }

    /// <inheritdoc />
    [SuppressMessage("Major Code Smell", "S4462:Calls to \"async\" methods should not be blocking", Justification = "IXmlRepository is synchronous by contract; a key is written once every 90 days.")]
    public void StoreElement(XElement element, string friendlyName)
    {
        ArgumentNullException.ThrowIfNull(element);

        using var session = store.LightweightSession();
        session.Store(new DataProtectionKey
        {
            Id = string.IsNullOrWhiteSpace(friendlyName) ? Guid.NewGuid().ToString("N") : friendlyName,
            Xml = element.ToString(SaveOptions.DisableFormatting),
        });
        session.SaveChangesAsync().GetAwaiter().GetResult();
    }
}
