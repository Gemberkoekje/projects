using JasperFx;
using Kluskat.infrastructure.Adapters.Application;
using Kluskat.infrastructure.Adapters.DataProtection;
using Kluskat.infrastructure.MartenDb;
using Kluskat.infrastructure.Services;
using Marten;
using Marten.Exceptions;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using System.Diagnostics.CodeAnalysis;
using Testcontainers.PostgreSql;
using Weasel.Core;
using static Kluskat.test.TestHelpers.Fixtures;

namespace Kluskat.test.Postgres;

/// <summary>
/// Households on a real PostgreSQL, through the real Marten set-up: they never see or touch each
/// other's chores, and the data of the one-user days moves to the owner and stays playable.
/// </summary>
[NonParallelizable]
public sealed class Huishoudens_specs : IAsyncDisposable
{
    private readonly PostgreSqlContainer postgres = new PostgreSqlBuilder("postgres:17").Build();

    [OneTimeSetUp]
    public Task StartenAsync() => postgres.StartAsync();

    [OneTimeTearDown]
    public async Task StoppenAsync() => await postgres.DisposeAsync();

    /// <inheritdoc />
    public ValueTask DisposeAsync() => postgres.DisposeAsync();

    [Test]
    public async Task a_household_never_sees_another_households_chores()
    {
        using var store = DocumentStore.For(o => MartenOpties.Instellen(o, NieuweDatabase()));
        var arie = GebruikerId.Next();
        var sanne = GebruikerId.Next();
        var id = await ToevoegenAsync(store, arie);

        (await Overzichten(store, arie).ActieveAsync()).Should().ContainSingle();
        (await Overzichten(store, sanne).ActieveAsync()).Should().BeEmpty();
        (await Overzichten(store, arie).AlleAsync()).Should().ContainSingle();
        (await Overzichten(store, sanne).AlleAsync()).Should().BeEmpty();
        (await Repository(store, sanne).LadenAsync(id)).IsValid.Should().BeFalse();
        (await Repository(store, arie).LadenAsync(id)).IsValid.Should().BeTrue();
    }

    [Test]
    public async Task a_housemate_works_on_the_shared_list_and_keeps_their_own_documents()
    {
        using var store = DocumentStore.For(o => MartenOpties.Instellen(o, NieuweDatabase()));
        var noor = GebruikerId.Next();
        var daan = GebruikerId.Next();
        var gedeeld = await ToevoegenAsync(store, noor);
        var geparkeerd = await ToevoegenAsync(store, daan);
        var daanBijNoor = Sessies(store, daan, noor);

        (await new MartenKlusOverzichtStore(daanBijNoor).ActieveAsync()).Select(k => k.KlusId).Should().Equal(gedeeld);
        var klus = await Repository(daanBijNoor).LadenAsync(gedeeld);
        (await Repository(daanBijNoor).OpslaanAsync(klus.Value.Gedaan(Nu, viaBeheer: false).Value)).IsValid.Should().BeTrue("a housemate's Gedaan lands on the shared stream");
        await new MartenVoltooiingStore(daanBijNoor).ToevoegenAsync(Voltooid(Nu));
        await new MartenProfielStore(daanBijNoor).OpslaanAsync(new Profiel { Accessoire = Accessoire.Bril });

        (await Overzichten(store, noor).ActieveAsync()).Single().KeerGedaan.Should().Be(1, "Noor sees the klus move on");
        (await new MartenVoltooiingStore(Sessies(store, noor)).AlleAsync()).Should().BeEmpty("the completion is Daan's");
        (await new MartenVoltooiingStore(Sessies(store, daan)).AlleAsync()).Should().ContainSingle();
        (await new MartenProfielStore(Sessies(store, daan)).LadenAsync()).Accessoire.Should().Be(Accessoire.Bril);
        (await Overzichten(store, daan).ActieveAsync()).Select(k => k.KlusId).Should().Equal([geparkeerd], "Daan's own list waits, untouched");
    }

    [Test]
    public async Task holds_live_on_the_shared_list_and_are_replaced_per_person()
    {
        using var store = DocumentStore.For(o => MartenOpties.Instellen(o, NieuweDatabase()));
        var noor = GebruikerId.Next();
        var daan = GebruikerId.Next();
        var vanNoor = new MartenVasthoudingStore(Sessies(store, noor));
        var vanDaan = new MartenVasthoudingStore(Sessies(store, daan, noor));
        static Vasthouding Houd(GebruikerId door) => new Vasthouding { Id = Guid.NewGuid(), Door = (Guid)(Uuid)door, Tot = Nu.AddMinutes(30) };

        await vanNoor.VervangenAsync(noor, [Houd(noor)]);
        await vanDaan.VervangenAsync(daan, [Houd(daan), Houd(daan)]);
        await vanDaan.VervangenAsync(daan, [Houd(daan)]);

        (await vanNoor.AlleAsync()).Should().HaveCount(2, "one of Noor's, and Daan's latest one");
        await vanDaan.VervangenAsync(daan, []);
        (await vanNoor.AlleAsync()).Should().ContainSingle().Which.Door.Should().Be((Guid)(Uuid)noor);
        (await new MartenVasthoudingStore(Sessies(store, daan)).AlleAsync()).Should().BeEmpty("Daan's own list holds nothing");
    }

    [Test]
    public async Task accounts_are_found_by_the_list_they_share()
    {
        using var store = DocumentStore.For(o => MartenOpties.Instellen(o, NieuweDatabase()));
        var gebruikers = new MartenGebruikerStore(store);
        var noor = new Gebruiker { Id = Guid.NewGuid(), Naam = "Noor" };
        var daan = new Gebruiker { Id = Guid.NewGuid(), Naam = "Daan", Huishouden = noor.Id, HuishoudenSinds = Nu };
        await gebruikers.OpslaanAsync(noor);
        await gebruikers.OpslaanAsync(daan);

        (await gebruikers.OpLijstAsync(noor.GebruikerId)).Should().ContainSingle().Which.Lijst.Should().Be(noor.GebruikerId);
        (await gebruikers.OpLijstAsync(daan.GebruikerId)).Should().BeEmpty();
    }

    [Test]
    public async Task an_append_to_another_households_stream_is_refused()
    {
        using var store = DocumentStore.For(o => MartenOpties.Instellen(o, NieuweDatabase()));
        var id = await ToevoegenAsync(store, GebruikerId.Next());

        var indringer = new MartenEventStore(Sessies(store, GebruikerId.Next()));
        var poging = async () => await indringer.SaveEventsAsync((Uuid)id, 1, [new KlusGeschrapt()]);

        await poging.Should().ThrowAsync<MartenCommandException>();
    }

    [Test]
    public async Task each_household_has_its_own_sessie_and_profiel()
    {
        using var store = DocumentStore.For(o => MartenOpties.Instellen(o, NieuweDatabase()));
        var arie = GebruikerId.Next();
        var sanne = GebruikerId.Next();

        await new MartenProfielStore(Sessies(store, arie)).OpslaanAsync(new Profiel { Accessoire = Accessoire.Kroon });
        await new MartenProfielStore(Sessies(store, sanne)).OpslaanAsync(new Profiel { Accessoire = Accessoire.Strikje });

        (await new MartenProfielStore(Sessies(store, arie)).LadenAsync()).Accessoire.Should().Be(Accessoire.Kroon);
        (await new MartenProfielStore(Sessies(store, sanne)).LadenAsync()).Accessoire.Should().Be(Accessoire.Strikje);
    }

    [Test]
    public async Task a_store_without_a_household_refuses_to_guess()
    {
        using var store = DocumentStore.For(o => MartenOpties.Instellen(o, NieuweDatabase()));
        var zonder = new MartenKlusOverzichtStore(new HuishoudenSessies(store, new HuidigHuishouden()));

        var poging = async () => await zonder.ActieveAsync();

        await poging.Should().ThrowAsync<InvalidOperationException>();
    }

    [Test]
    public async Task accounts_are_found_by_their_sign_in()
    {
        using var store = DocumentStore.For(o => MartenOpties.Instellen(o, NieuweDatabase()));
        var gebruikers = new MartenGebruikerStore(store);
        var eigenaar = new Gebruiker { Id = Guid.NewGuid(), Email = "e@example.org", IsEigenaar = true, Logins = ["google:1"] };
        await gebruikers.OpslaanAsync(eigenaar);
        await gebruikers.OpslaanAsync(new Gebruiker { Id = Guid.NewGuid(), Logins = ["microsoft:2"] });

        (await gebruikers.MetLoginAsync("google:1")).Value.Id.Should().Be(eigenaar.Id);
        (await gebruikers.MetLoginAsync("google:3")).IsValid.Should().BeFalse();
        (await gebruikers.EigenaarAsync()).Value.Id.Should().Be(eigenaar.Id);
        (await gebruikers.AlleAsync()).Should().HaveCount(2);
    }

    [Test]
    public async Task invites_and_pairs_are_found_by_token_inviter_and_either_side()
    {
        using var store = DocumentStore.For(o => MartenOpties.Instellen(o, NieuweDatabase()));
        var uitnodigingen = new MartenUitnodigingStore(store);
        var maatschappen = new MartenMaatschapStore(store);
        var arie = GebruikerId.Next();
        var sanne = GebruikerId.Next();
        var uitnodiging = Uitnodiging.Nieuw(arie, Nu);
        await uitnodigingen.OpslaanAsync(uitnodiging);
        await maatschappen.OpslaanAsync(new Maatschap { Id = Guid.NewGuid(), A = (Guid)(Uuid)arie, B = (Guid)(Uuid)sanne, Sinds = Nu });

        (await uitnodigingen.LadenAsync(uitnodiging.Id)).Value.Van.Should().Be((Guid)(Uuid)arie);
        (await uitnodigingen.LadenAsync("verzonnen")).IsValid.Should().BeFalse();
        (await uitnodigingen.VanAsync(arie)).Should().ContainSingle();
        (await uitnodigingen.VanAsync(sanne)).Should().BeEmpty();
        (await maatschappen.VanAsync(arie)).Should().ContainSingle();
        (await maatschappen.VanAsync(sanne)).Should().ContainSingle();
        (await maatschappen.VanAsync(GebruikerId.Next())).Should().BeEmpty();
    }

    [Test]
    public async Task a_maatje_reads_the_other_households_log_and_outfit_and_nothing_else_does()
    {
        using var store = DocumentStore.For(o => MartenOpties.Instellen(o, NieuweDatabase()));
        var arie = GebruikerId.Next();
        var sanne = GebruikerId.Next();
        await new MartenVoltooiingStore(Sessies(store, sanne)).ToevoegenAsync(Voltooid(Nu) with { Naam = "WC schoonmaken" });
        await new MartenProfielStore(Sessies(store, sanne)).OpslaanAsync(new Profiel { Accessoire = Accessoire.Feestmuts });

        var inzage = new MartenMaatjeInzage(store);

        (await inzage.VoltooiingenAsync(sanne)).Should().ContainSingle().Which.Naam.Should().Be("WC schoonmaken");
        (await inzage.ProfielAsync(sanne)).Accessoire.Should().Be(Accessoire.Feestmuts);
        (await new MartenVoltooiingStore(Sessies(store, arie)).AlleAsync()).Should().BeEmpty("Arie's own household is still his own");
    }

    [Test]
    public async Task cheers_are_found_by_both_sides_and_seen_ones_drop_off()
    {
        using var store = DocumentStore.For(o => MartenOpties.Instellen(o, NieuweDatabase()));
        var aanmoedigingen = new MartenAanmoedigingStore(store);
        var arie = GebruikerId.Next();
        var sanne = GebruikerId.Next();
        var nieuw = new Aanmoediging { Id = Guid.NewGuid(), Van = (Guid)(Uuid)sanne, Voor = (Guid)(Uuid)arie, VoltooiingId = Guid.NewGuid(), Sticker = Sticker.Knap, Op = Nu };
        var gezien = nieuw with { Id = Guid.NewGuid(), VoltooiingId = Guid.NewGuid(), Gezien = true, GezienOp = Nu };
        await aanmoedigingen.OpslaanAsync([nieuw, gezien]);

        (await aanmoedigingen.GegevenAsync(sanne, arie)).Should().HaveCount(2);
        (await aanmoedigingen.GegevenAsync(arie, sanne)).Should().BeEmpty();
        (await aanmoedigingen.NieuwVoorAsync(arie)).Should().ContainSingle().Which.Id.Should().Be(nieuw.Id);
        (await aanmoedigingen.NieuwVoorAsync(sanne)).Should().BeEmpty();
    }

    [Test]
    public async Task the_one_user_data_moves_to_the_owner_and_stays_playable()
    {
        var database = NieuweDatabase();
        var klusId = Guid.NewGuid();

        // The database as the one-user Kluskat left it: no tenancy anywhere.
        using (var oud = DocumentStore.For(o => OudeOpties(o, database)))
        {
            using var session = oud.LightweightSession();
            session.Events.StartStream(
                klusId,
                new KlusToegevoegd { Ruimte = "Toiletruimte", Naam = "WC schoonmaken", IntervalDagen = 14, Grootte = Grootte.Klein, LaatstGedaan = Nu.AddDays(-20) },
                new KlusGedaan { GedaanOp = Nu.AddDays(-3) });
            session.Store(new KlusOverzicht { Id = klusId, Ruimte = "Toiletruimte", Naam = "WC schoonmaken", IntervalDagen = 14, Grootte = Grootte.Klein, LaatstGedaan = Nu.AddDays(-3), KeerGedaan = 1 });
            session.Store(new Voltooiing { Id = Guid.NewGuid(), KlusId = klusId, Naam = "WC schoonmaken", Op = Nu.AddDays(-3) });
            session.Store(new Profiel { Accessoire = Accessoire.Strikje });
            session.Store(new Sessie { LaatsteActiviteit = Nu });
            session.Store(new DataProtectionSleutel { Id = "key-1", Xml = "<key />" });
            await session.SaveChangesAsync();
        }

        using var store = DocumentStore.For(o => MartenOpties.Instellen(o, database));
        await store.Storage.ApplyAllConfiguredChangesToDatabaseAsync();
        var verhuizer = new VerhuisService(store, NullLogger<VerhuisService>.Instance);
        var eigenaar = GebruikerId.Next();

        var verhuisd = await verhuizer.VerhuizenAsync(eigenaar);

        verhuisd.Values.Sum().Should().Be(4 + 1 + 2, "four household documents, one stream and its two events");
        (await Overzichten(store, eigenaar).ActieveAsync()).Should().ContainSingle().Which.KeerGedaan.Should().Be(1);
        (await new MartenVoltooiingStore(Sessies(store, eigenaar)).AlleAsync()).Should().ContainSingle();
        (await new MartenProfielStore(Sessies(store, eigenaar)).LadenAsync()).Accessoire.Should().Be(Accessoire.Strikje);
        (await new MartenSessieStore(Sessies(store, eigenaar)).LadenAsync()).LaatsteActiviteit.Should().Be(Nu);
        new MartenXmlRepository(store).GetAllElements().Should().ContainSingle("the keys are shared and stay where they are");

        var repository = Repository(store, eigenaar);
        var klus = await repository.LadenAsync(KlusId.Create((Uuid)klusId));
        klus.IsValid.Should().BeTrue();
        var gedaan = klus.Value.Gedaan(Nu, viaBeheer: false);
        (await repository.OpslaanAsync(gedaan.Value)).IsValid.Should().BeTrue("the owner keeps playing on the moved stream");

        (await verhuizer.VerhuizenAsync(eigenaar)).Should().BeEmpty("a second start has nothing left to move");
    }

    /// <summary>The Marten set-up of the one-user Kluskat, before households.</summary>
    private static void OudeOpties(StoreOptions options, string connectionString)
    {
        options.Connection(connectionString);
        options.AutoCreateSchemaObjects = AutoCreate.CreateOrUpdate;
        options.UseSystemTextJsonForSerialization(EnumStorage.AsString);
        options.Events.AddEventTypes([typeof(KlusToegevoegd), typeof(KlusGedaan)]);
        options.Schema.For<KlusOverzicht>().Identity(x => x.Id);
        options.Schema.For<Voltooiing>().Identity(x => x.Id);
        options.Schema.For<Sessie>().Identity(x => x.Id);
        options.Schema.For<Profiel>().Identity(x => x.Id);
        options.Schema.For<DataProtectionSleutel>().Identity(x => x.Id);
    }

    private static HuishoudenSessies Sessies(IDocumentStore store, GebruikerId gebruiker)
        => Sessies(store, gebruiker, gebruiker);

    private static HuishoudenSessies Sessies(IDocumentStore store, GebruikerId gebruiker, GebruikerId lijst)
    {
        var huishouden = new HuidigHuishouden();
        huishouden.Kiezen(gebruiker, lijst);
        return new HuishoudenSessies(store, huishouden);
    }

    private static MartenKlusOverzichtStore Overzichten(IDocumentStore store, GebruikerId gebruiker)
        => new MartenKlusOverzichtStore(Sessies(store, gebruiker));

    private static MartenKlusRepository Repository(IDocumentStore store, GebruikerId gebruiker)
        => Repository(Sessies(store, gebruiker));

    private static MartenKlusRepository Repository(HuishoudenSessies sessies)
        => new MartenKlusRepository(new KlusRepository(new MartenEventStore(sessies)), sessies, NullLogger<MartenKlusRepository>.Instance);

    private static async Task<KlusId> ToevoegenAsync(IDocumentStore store, GebruikerId gebruiker)
    {
        var klus = NieuweKlus(Data("WC schoonmaken"), Nu.AddDays(-10));
        (await Repository(store, gebruiker).OpslaanAsync(klus)).IsValid.Should().BeTrue();
        return klus.Id;
    }

    /// <summary>A fresh, empty database on the container, so every spec starts from nothing.</summary>
    [SuppressMessage("Security", "S2077:Formatting SQL queries is security-sensitive", Justification = "The database name is made here from a Guid.")]
    [SuppressMessage("Security", "CA2100:Review SQL queries for security vulnerabilities", Justification = "The database name is made here from a Guid.")]
    private string NieuweDatabase()
    {
        var naam = $"kluskat_{Guid.NewGuid():N}";

        using var connection = new NpgsqlConnection(postgres.GetConnectionString());
        connection.Open();
        using var command = new NpgsqlCommand($"CREATE DATABASE {naam}", connection);
        command.ExecuteNonQuery();

        return new NpgsqlConnectionStringBuilder(postgres.GetConnectionString()) { Database = naam }.ConnectionString;
    }
}
