using Kluskat.application.Commands;
using Kluskat.application.Queries;
using Microsoft.Extensions.Logging.Abstractions;
using static Kluskat.test.TestHelpers.Fixtures;

namespace Kluskat.test.Commands;

/// <summary>
/// Two housemates on one list (DESIGN.md §10.3): different klussen at the same moment, and undo of
/// your own Gedaan only. The list (events, overviews, holds) is shared; the completion log, skips and
/// profile are each their own, as in the real tenants.
/// </summary>
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public sealed class Gedeelde_lijst_specs
{
    private readonly InMemoryEventStore events = new InMemoryEventStore();
    private readonly InMemoryKlusOverzichtStore overzichten = new InMemoryKlusOverzichtStore();
    private readonly InMemoryVasthoudingStore vasthoudingen = new InMemoryVasthoudingStore();
    private readonly InMemoryGebruikerStore gebruikers = new InMemoryGebruikerStore();

    private readonly Persoon noor = new Persoon(new Gebruiker { Id = Guid.NewGuid(), Naam = "Noor", Dier = Dier.Konijn });
    private readonly Persoon daan;

    public Gedeelde_lijst_specs()
    {
        daan = new Persoon(new Gebruiker { Id = Guid.NewGuid(), Naam = "Daan", Dier = Dier.Kat, Huishouden = noor.Gebruiker.Id, HuishoudenSinds = Nu });
    }

    private IKlusRepository Repository => new InMemoryKlusRepository(events, overzichten);

    [SetUp]
    public async Task VullenAsync()
    {
        await gebruikers.OpslaanAsync(noor.Gebruiker);
        await gebruikers.OpslaanAsync(daan.Gebruiker);
    }

    [Test]
    public async Task two_housemates_looking_at_once_get_different_klussen()
    {
        using var klok = Clock.SetTimeForCurrentContext(() => Nu);
        var stofzuigen = await ToevoegenAsync(Data("Stofzuigen"), Nu.AddDays(-20));
        var wc = await ToevoegenAsync(Data("WC schoonmaken"), Nu.AddDays(-9));

        var voorNoor = await KijkenAsync(noor);
        var voorDaan = await KijkenAsync(daan);

        voorNoor.Klus.KlusId.Should().Be(stofzuigen);
        voorDaan.Klus.KlusId.Should().Be(wc);
        vasthoudingen.Alle.Should().HaveCount(2);
        vasthoudingen.Alle.Single(v => v.Door == noor.Gebruiker.Id).Tot.Should().Be(Nu + Vasthouding.Duur);
    }

    [Test]
    public async Task the_last_klus_left_is_offered_anyway_with_who_has_it()
    {
        using var klok = Clock.SetTimeForCurrentContext(() => Nu);
        var stofzuigen = await ToevoegenAsync(Data("Stofzuigen"), Nu.AddDays(-20));
        await KijkenAsync(noor);

        var voorDaan = await KijkenAsync(daan);

        voorDaan.Klus.KlusId.Should().Be(stofzuigen);
        voorDaan.BezigDoor.Should().Be("Noor");
        vasthoudingen.Alle.Should().ContainSingle().Which.Door.Should().Be(noor.Gebruiker.Id, "Daan does not take over Noor's hold");
    }

    [Test]
    public async Task a_hold_wears_off_after_half_an_hour()
    {
        var stofzuigen = await ToevoegenAsync(Data("Stofzuigen"), Nu.AddDays(-20));
        await ToevoegenAsync(Data("WC schoonmaken"), Nu.AddDays(-9));
        using (Clock.SetTimeForCurrentContext(() => Nu))
        {
            await KijkenAsync(noor);
        }

        using var klok = Clock.SetTimeForCurrentContext(() => Nu + Vasthouding.Duur);
        (await KijkenAsync(daan)).Klus.KlusId.Should().Be(stofzuigen);
    }

    [Test]
    public async Task looking_again_replaces_what_was_held_and_gedaan_lets_go()
    {
        using var klok = Clock.SetTimeForCurrentContext(() => Nu);
        var stofzuigen = await ToevoegenAsync(Data("Stofzuigen"), Nu.AddDays(-20));
        await ToevoegenAsync(Data("WC schoonmaken"), Nu.AddDays(-9));
        await KijkenAsync(noor);

        await new KlusOverslaanHandler(Repository, noor.Sessies, NullLogger<KlusOverslaanHandler>.Instance)
            .HandleAsync(new KlusOverslaan { KlusId = stofzuigen, Reden = OverslaanReden.GeenZin });
        var daarna = await KijkenAsync(noor);

        vasthoudingen.Alle.Should().ContainSingle().Which.Id.Should().Be((Guid)(Uuid)daarna.Klus.KlusId);

        await Vasthouden(noor).HandleAsync(new KlussenVasthouden());
        vasthoudingen.Alle.Should().BeEmpty();
    }

    [Test]
    public async Task someone_alone_on_a_list_holds_nothing()
    {
        using var klok = Clock.SetTimeForCurrentContext(() => Nu);
        var sanne = new Persoon(new Gebruiker { Id = Guid.NewGuid(), Naam = "Sanne" });
        await gebruikers.OpslaanAsync(sanne.Gebruiker);
        await ToevoegenAsync(Data("Stofzuigen"), Nu.AddDays(-20));

        await KijkenAsync(sanne);

        vasthoudingen.Alle.Should().BeEmpty();
    }

    [Test]
    public async Task a_gedaan_by_either_moves_the_klus_on_for_both_and_counts_for_whoever_did_it()
    {
        using var klok = Clock.SetTimeForCurrentContext(() => Nu);
        var stofzuigen = await ToevoegenAsync(Data("Stofzuigen"), Nu.AddDays(-20));

        await GedaanAsync(daan, stofzuigen);

        (await KijkenAsync(noor)).Uitkomst.Should().Be(KeuzeUitkomst.NiksTeDoen);
        daan.Voltooiingen.Log.Should().ContainSingle();
        noor.Voltooiingen.Log.Should().BeEmpty();
    }

    [Test]
    public async Task undo_only_takes_back_your_own_gedaan_while_it_is_the_latest()
    {
        var stofzuigen = await ToevoegenAsync(Data("Stofzuigen"), Nu.AddDays(-20));
        using (Clock.SetTimeForCurrentContext(() => Nu))
        {
            await GedaanAsync(noor, stofzuigen);
        }

        using var klok = Clock.SetTimeForCurrentContext(() => Nu.AddMinutes(10));
        await GedaanAsync(daan, stofzuigen);

        (await WinstAsync(noor, stofzuigen)).Klus.KanTerugdraaien.Should().BeFalse("Daan did it since");
        (await WinstAsync(daan, stofzuigen)).Klus.KanTerugdraaien.Should().BeTrue();

        var vanNoor = await TerugdraaienAsync(noor, stofzuigen);
        var vanDaan = await TerugdraaienAsync(daan, stofzuigen);

        vanNoor.IsValid.Should().BeFalse();
        vanDaan.IsValid.Should().BeTrue();
        noor.Voltooiingen.Log.Should().ContainSingle("Noor's Gedaan stands");
        daan.Voltooiingen.Log.Should().BeEmpty();
        overzichten.Alle.Single().LaatstGedaan.Should().Be(Nu, "the klus is back at Noor's Gedaan");
    }

    private async Task<KlusId> ToevoegenAsync(Klus.Data data, DateTime laatstGedaan)
    {
        var klus = NieuweKlus(data, laatstGedaan);
        await Repository.OpslaanAsync(klus);
        return klus.Id;
    }

    private async Task<Keuze> KijkenAsync(Persoon persoon)
    {
        var keuze = (await new VolgendeKlusOphalenHandler(persoon.Huishouden, overzichten, persoon.Sessies, persoon.Profielen, vasthoudingen, gebruikers)
            .HandleAsync(new VolgendeKlusOphalen())).Value;

        await Vasthouden(persoon).HandleAsync(new KlussenVasthouden
        {
            Klussen = [.. keuze.Opties.Where(o => string.IsNullOrEmpty(o.BezigDoor)).Select(o => o.Klus.KlusId)],
        });

        return keuze;
    }

    private KlussenVasthoudenHandler Vasthouden(Persoon persoon) => new KlussenVasthoudenHandler(persoon.Huishouden, gebruikers, vasthoudingen);

    private Task<Result> GedaanAsync(Persoon persoon, KlusId id)
        => new KlusGedaanMeldenHandler(Repository, persoon.Voltooiingen, persoon.Sessies, NullLogger<KlusGedaanMeldenHandler>.Instance)
            .HandleAsync(new KlusGedaanMelden { KlusId = id });

    private Task<Result> TerugdraaienAsync(Persoon persoon, KlusId id)
        => new GedaanTerugdraaienHandler(Repository, persoon.Voltooiingen, NullLogger<GedaanTerugdraaienHandler>.Instance)
            .HandleAsync(new GedaanTerugdraaien { KlusId = id });

    private async Task<Overwinning> WinstAsync(Persoon persoon, KlusId id)
        => (await new OverwinningOphalenHandler(overzichten, persoon.Voltooiingen, persoon.Profielen).HandleAsync(new OverwinningOphalen { KlusId = id })).Value;

    /// <summary>One housemate: the account and its own documents.</summary>
    private sealed class Persoon
    {
        public Persoon(Gebruiker gebruiker)
        {
            Gebruiker = gebruiker;
            Huishouden.Kiezen(gebruiker.GebruikerId, gebruiker.Lijst);
        }

        public Gebruiker Gebruiker { get; }

        public HuidigHuishouden Huishouden { get; } = new HuidigHuishouden();

        public InMemoryVoltooiingStore Voltooiingen { get; } = new InMemoryVoltooiingStore();

        public InMemorySessieStore Sessies { get; } = new InMemorySessieStore();

        public InMemoryProfielStore Profielen { get; } = new InMemoryProfielStore();
    }
}
