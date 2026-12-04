using JasperFx;
using Kluskat.core.Events;
using Kluskat.infrastructure.Adapters.DataProtection;
using Marten;
using Weasel.Core;

namespace Kluskat.infrastructure.MartenDb;

/// <summary>
/// How Kluskat uses Marten, in one place, so the web app and the Postgres specs run on the very same
/// set-up.
/// </summary>
/// <remarks>
/// <para>
/// Households are Marten tenants, keyed by <see cref="HuishoudenSessies.TenantVan"/>. The documents of
/// a household are <em>conjoined</em> multi-tenanted: one table, a <c>tenant_id</c> column in the key,
/// and every query filtered by the session's tenant.
/// </para>
/// <para>
/// The event store deliberately keeps its single-tenant schema. Marten 9.14 cannot migrate an existing
/// event store to conjoined tenancy (its migration adds the new stream foreign key twice and rolls
/// back), and the events are the one thing that may never be lost. Marten still stamps every stream
/// and event with the writing session's tenant and refuses an append from another tenant, so writes
/// stay within the household; reads are guarded by <c>MartenKlusRepository</c>, which only loads a
/// klus whose overview is in the household.
/// </para>
/// </remarks>
public static class MartenOpties
{
    /// <summary>Applies Kluskat's Marten set-up.</summary>
    /// <param name="options">The options to fill in.</param>
    /// <param name="connectionString">The PostgreSQL connection string.</param>
    public static void Instellen(StoreOptions options, string connectionString)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        options.Connection(connectionString);
        options.AutoCreateSchemaObjects = AutoCreate.CreateOrUpdate;

        // Enums by name: the stream is kept forever and an integer would silently change meaning the
        // day somebody inserts a member.
        options.UseSystemTextJsonForSerialization(EnumStorage.AsString);

        options.Events.AddEventTypes(
        [
            typeof(KlusToegevoegd),
            typeof(KlusAangepast),
            typeof(KlusGedaan),
            typeof(KlusGedaanTeruggedraaid),
            typeof(KlusOvergeslagen),
            typeof(KlusGeschrapt),
        ]);

        // A household's own documents.
        options.Schema.For<KlusOverzicht>().Identity(x => x.Id).MultiTenanted();
        options.Schema.For<Voltooiing>().Identity(x => x.Id).MultiTenanted();
        options.Schema.For<Sessie>().Identity(x => x.Id).MultiTenanted();
        options.Schema.For<Profiel>().Identity(x => x.Id).MultiTenanted();
        options.Schema.For<Vasthouding>().Identity(x => x.Id).MultiTenanted();

        // Shared by every household.
        options.Schema.For<Gebruiker>().Identity(x => x.Id);
        options.Schema.For<Uitnodiging>().Identity(x => x.Id);
        options.Schema.For<Maatschap>().Identity(x => x.Id);
        options.Schema.For<Aanmoediging>().Identity(x => x.Id);
        options.Schema.For<DataProtectionSleutel>().Identity(x => x.Id);
    }

    /// <summary>The documents that belong to a household, for the move of old single-household data.</summary>
    internal static IReadOnlyList<Type> HuishoudenDocumenten { get; } = [typeof(KlusOverzicht), typeof(Voltooiing), typeof(Sessie), typeof(Profiel), typeof(Vasthouding)];
}
