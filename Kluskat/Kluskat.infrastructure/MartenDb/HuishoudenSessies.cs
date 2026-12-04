using Marten;
using System.Globalization;

namespace Kluskat.infrastructure.MartenDb;

/// <summary>
/// Opens Marten sessions for the <see cref="HuidigHuishouden"/>: the one place where a household turns
/// into a tenant. Every store that holds household data opens its sessions here, never on the
/// <see cref="IDocumentStore"/> itself.
/// </summary>
/// <remarks>
/// Two kinds, since housemates share a list (DESIGN.md §10.5): the <em>list</em> (klus streams,
/// <see cref="KlusOverzicht"/>, holds) lives in the tenant of <see cref="HuidigHuishouden.Lijst"/>; the
/// <em>personal</em> documents (<see cref="Voltooiing"/>, <see cref="Sessie"/>, <see cref="Profiel"/>)
/// in the tenant of <see cref="HuidigHuishouden.Gebruiker"/>. For an account on its own list the two
/// are the same tenant, which is where every row was before.
/// </remarks>
public sealed class HuishoudenSessies(IDocumentStore store, HuidigHuishouden huishouden)
{
    private readonly IDocumentStore store = store ?? throw new ArgumentNullException(nameof(store));
    private readonly HuidigHuishouden huishouden = huishouden ?? throw new ArgumentNullException(nameof(huishouden));

    /// <summary>A read-only session on the household's list.</summary>
    /// <returns>A session the caller disposes.</returns>
    /// <exception cref="InvalidOperationException">No household was chosen in this scope.</exception>
    public IQuerySession LijstLezen() => store.QuerySession(Tenant(h => h.Lijst));

    /// <summary>A writing session on the household's list.</summary>
    /// <returns>A session the caller disposes.</returns>
    /// <exception cref="InvalidOperationException">No household was chosen in this scope.</exception>
    public IDocumentSession LijstSchrijven() => store.LightweightSession(Tenant(h => h.Lijst));

    /// <summary>A read-only session on the account's own documents.</summary>
    /// <returns>A session the caller disposes.</returns>
    /// <exception cref="InvalidOperationException">No household was chosen in this scope.</exception>
    public IQuerySession EigenLezen() => store.QuerySession(Tenant(h => h.Gebruiker));

    /// <summary>A writing session on the account's own documents.</summary>
    /// <returns>A session the caller disposes.</returns>
    /// <exception cref="InvalidOperationException">No household was chosen in this scope.</exception>
    public IDocumentSession EigenSchrijven() => store.LightweightSession(Tenant(h => h.Gebruiker));

    /// <summary>The Marten tenant id of an account: its id as 32 hex digits.</summary>
    /// <param name="gebruiker">The account.</param>
    /// <returns>The tenant id.</returns>
    public static string TenantVan(GebruikerId gebruiker) => ((Guid)(Uuid)gebruiker).ToString("N", CultureInfo.InvariantCulture);

    private string Tenant(Func<HuidigHuishouden, GebruikerId> welke) => huishouden.IsGekozen
        ? TenantVan(welke(huishouden))
        : throw new InvalidOperationException("No household was chosen for this scope; the stores cannot know whose data to use.");
}
