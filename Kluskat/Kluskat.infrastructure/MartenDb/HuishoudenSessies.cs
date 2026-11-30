using Marten;
using System.Globalization;

namespace Kluskat.infrastructure.MartenDb;

/// <summary>
/// Opens Marten sessions for the <see cref="HuidigHuishouden"/>: the one place where a household turns
/// into a tenant. Every store that holds household data opens its sessions here, never on the
/// <see cref="IDocumentStore"/> itself.
/// </summary>
public sealed class HuishoudenSessies(IDocumentStore store, HuidigHuishouden huishouden)
{
    private readonly IDocumentStore store = store ?? throw new ArgumentNullException(nameof(store));
    private readonly HuidigHuishouden huishouden = huishouden ?? throw new ArgumentNullException(nameof(huishouden));

    /// <summary>A read-only session on the household.</summary>
    /// <returns>A session the caller disposes.</returns>
    /// <exception cref="InvalidOperationException">No household was chosen in this scope.</exception>
    public IQuerySession Lezen() => store.QuerySession(Tenant());

    /// <summary>A writing session on the household.</summary>
    /// <returns>A session the caller disposes.</returns>
    /// <exception cref="InvalidOperationException">No household was chosen in this scope.</exception>
    public IDocumentSession Schrijven() => store.LightweightSession(Tenant());

    /// <summary>The Marten tenant id of a household: its account id as 32 hex digits.</summary>
    /// <param name="gebruiker">The account.</param>
    /// <returns>The tenant id.</returns>
    public static string TenantVan(GebruikerId gebruiker) => ((Guid)(Uuid)gebruiker).ToString("N", CultureInfo.InvariantCulture);

    private string Tenant() => huishouden.IsGekozen
        ? TenantVan(huishouden.Gebruiker)
        : throw new InvalidOperationException("No household was chosen for this scope; the stores cannot know whose data to use.");
}
