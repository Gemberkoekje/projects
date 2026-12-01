using Kluskat.application.Commands;
using Kluskat.application.Queries;
using Microsoft.Extensions.Logging.Abstractions;
using static Kluskat.test.TestHelpers.Fixtures;

namespace Kluskat.test.Commands;

/// <summary>The klus screen end to end, over the real handlers and in-memory stores.</summary>
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public sealed class Klusscherm_specs
{
    private readonly InMemoryEventStore events = new InMemoryEventStore();
    private readonly InMemoryKlusOverzichtStore overzichten = new InMemoryKlusOverzichtStore();
    private readonly InMemorySessieStore sessies = new InMemorySessieStore();
    private readonly InMemoryVoltooiingStore voltooiingen = new InMemoryVoltooiingStore();
    private readonly InMemoryProfielStore profielen = new InMemoryProfielStore();
    private readonly InMemoryVasthoudingStore vasthoudingen = new InMemoryVasthoudingStore();
    private readonly InMemoryGebruikerStore gebruikers = new InMemoryGebruikerStore();
    private readonly HuidigHuishouden alleen = Huishouden(GebruikerId.Next());

    private IKlusRepository Repository => new InMemoryKlusRepository(events, overzichten);

    [Test]
    public async Task gedaan_logs_a_completion_that_the_win_screen_counts()
    {
        using var klok = Clock.SetTimeForCurrentContext(() => Nu);
        var id = await ToevoegenAsync(Data(), Nu.AddDays(-10));

        var result = await new KlusGedaanMeldenHandler(Repository, voltooiingen, sessies, NullLogger<KlusGedaanMeldenHandler>.Instance)
            .HandleAsync(new KlusGedaanMelden { KlusId = id });

        result.IsValid.Should().BeTrue();
        var winst = await new OverwinningOphalenHandler(overzichten, voltooiingen, profielen).HandleAsync(new OverwinningOphalen { KlusId = id });
        winst.Value.Beloning.Na.DezeWeek.Should().Be(1);
        winst.Value.Klus.KanTerugdraaien.Should().BeTrue();
    }

    [Test]
    public async Task a_done_klus_is_no_longer_offered()
    {
        using var klok = Clock.SetTimeForCurrentContext(() => Nu);
        var id = await ToevoegenAsync(Data(), Nu.AddDays(-10));

        await new KlusGedaanMeldenHandler(Repository, voltooiingen, sessies, NullLogger<KlusGedaanMeldenHandler>.Instance)
            .HandleAsync(new KlusGedaanMelden { KlusId = id });

        var keuze = await VolgendeAsync();
        keuze.Uitkomst.Should().Be(KeuzeUitkomst.NiksTeDoen);
    }

    [Test]
    public async Task terugdraaien_brings_the_klus_back_and_uncounts_it()
    {
        using var klok = Clock.SetTimeForCurrentContext(() => Nu);
        var id = await ToevoegenAsync(Data(), Nu.AddDays(-10));
        await new KlusGedaanMeldenHandler(Repository, voltooiingen, sessies, NullLogger<KlusGedaanMeldenHandler>.Instance)
            .HandleAsync(new KlusGedaanMelden { KlusId = id });

        var result = await new GedaanTerugdraaienHandler(Repository, voltooiingen, NullLogger<GedaanTerugdraaienHandler>.Instance)
            .HandleAsync(new GedaanTerugdraaien { KlusId = id });

        result.IsValid.Should().BeTrue();
        voltooiingen.Log.Should().BeEmpty();
        (await VolgendeAsync()).Klus.KlusId.Should().Be(id);
    }

    [Test]
    public async Task geen_tijd_records_the_skip_on_the_stream_and_caps_the_size()
    {
        using var klok = Clock.SetTimeForCurrentContext(() => Nu);
        var groot = await ToevoegenAsync(Data("Ramen", 84, Grootte.Groot), Nu.AddDays(-400));
        var klein = await ToevoegenAsync(Data("Deurknop", 14, Grootte.Klein), Nu.AddDays(-15));

        var result = await new KlusOverslaanHandler(Repository, sessies, NullLogger<KlusOverslaanHandler>.Instance)
            .HandleAsync(new KlusOverslaan { KlusId = groot, Reden = OverslaanReden.GeenTijd });

        result.IsValid.Should().BeTrue();
        events.Stream(groot).OfType<KlusOvergeslagen>().Should().ContainSingle();
        sessies.Sessie.MaxGrootte.Should().Be(Grootte.Middel);
        (await VolgendeAsync()).Klus.KlusId.Should().Be(klein);
    }

    [Test]
    public async Task startvulling_seeds_once()
    {
        using var klok = Clock.SetTimeForCurrentContext(() => Nu);
        var handler = new StartvullingToepassenHandler(Repository, overzichten, NullLogger<StartvullingToepassenHandler>.Instance);
        var command = new StartvullingToepassen { Klussen = [Data("Een"), Data("Twee")] };

        (await handler.HandleAsync(command)).IsValid.Should().BeTrue();
        (await handler.HandleAsync(command)).IsValid.Should().BeTrue();

        overzichten.Alle.Should().HaveCount(2);
    }

    [Test]
    public async Task was_al_gedaan_moves_the_klus_on_without_xp_or_a_maatje_seeing_it()
    {
        using var klok = Clock.SetTimeForCurrentContext(() => Nu);
        var id = await ToevoegenAsync(Data(), Nu.AddDays(-10));

        var result = await new KlusAlGedaanHandler(Repository, sessies, NullLogger<KlusAlGedaanHandler>.Instance)
            .HandleAsync(new KlusAlGedaan { KlusId = id });

        result.IsValid.Should().BeTrue();
        events.Stream(id).OfType<KlusGedaan>().Should().ContainSingle().Which.ViaBeheer.Should().BeTrue();
        voltooiingen.Log.Should().BeEmpty();
        (await VolgendeAsync()).Uitkomst.Should().Be(KeuzeUitkomst.NiksTeDoen);
    }

    [Test]
    public async Task was_al_gedaan_takes_a_skipped_klus_off_the_skipped_list()
    {
        using var klok = Clock.SetTimeForCurrentContext(() => Nu);
        var id = await ToevoegenAsync(Data(), Nu.AddDays(-10));
        await new KlusOverslaanHandler(Repository, sessies, NullLogger<KlusOverslaanHandler>.Instance)
            .HandleAsync(new KlusOverslaan { KlusId = id, Reden = OverslaanReden.GeenZin });

        await new KlusAlGedaanHandler(Repository, sessies, NullLogger<KlusAlGedaanHandler>.Instance)
            .HandleAsync(new KlusAlGedaan { KlusId = id });

        sessies.Sessie.Overgeslagen.Should().BeEmpty();
    }

    [Test]
    public async Task laat_me_kiezen_is_kept_on_the_profile_and_offers_a_choice()
    {
        using var klok = Clock.SetTimeForCurrentContext(() => Nu);
        await ToevoegenAsync(Data("Deurknop", 7, Grootte.Klein), Nu.AddDays(-10));
        await ToevoegenAsync(Data("Oven", 14, Grootte.Middel), Nu.AddDays(-20));
        await ToevoegenAsync(Data("Ramen", 84, Grootte.Groot), Nu.AddDays(-100));
        (await VolgendeAsync()).IsKeuze.Should().BeFalse();

        var result = await new ZelfKiezenInstellenHandler(profielen, NullLogger<ZelfKiezenInstellenHandler>.Instance)
            .HandleAsync(new ZelfKiezenInstellen { Aan = true });

        result.IsValid.Should().BeTrue();
        (await new ProfielOphalenHandler(voltooiingen, overzichten, profielen).HandleAsync(new ProfielOphalen())).Value.ZelfKiezen.Should().BeTrue();
        (await VolgendeAsync()).Opties.Select(o => o.Klus.Grootte).Should().Equal(Grootte.Klein, Grootte.Middel, Grootte.Groot);
    }

    [Test]
    public async Task the_starter_list_tops_up_what_a_cut_off_seed_left_out()
    {
        using var klok = Clock.SetTimeForCurrentContext(() => Nu);
        await ToevoegenAsync(Data("Stofzuigen", ruimte: "Woonkamer"), Nu.AddDays(-1));
        await ToevoegenAsync(Data("beddengoed verschonen", 14, Grootte.Middel, "Slaapkamer"), Nu.AddDays(-1));

        var result = await StarterlijstAsync(
            Data("Stofzuigen", ruimte: "Woonkamer"),
            Data("Beddengoed verschonen", 14, Grootte.Middel, "Slaapkamer"),
            Data("Matras keren", 84, ruimte: "Slaapkamer"),
            Data("Vuilnis buiten zetten", ruimte: "Afval"));

        result.IsValid.Should().BeTrue();
        overzichten.Alle.Select(k => $"{k.Ruimte}: {k.Naam}").Should().BeEquivalentTo(
            "Woonkamer: Stofzuigen", "Slaapkamer: beddengoed verschonen", "Slaapkamer: Matras keren", "Afval: Vuilnis buiten zetten");
        profielen.Profiel.StarterlijstToegepast.Should().BeTrue();
    }

    [Test]
    public async Task a_trimmed_starter_list_stays_trimmed()
    {
        using var klok = Clock.SetTimeForCurrentContext(() => Nu);
        var id = await ToevoegenAsync(Data("Matras keren", 84, ruimte: "Slaapkamer"), Nu.AddDays(-1));
        await new KlusSchrappenHandler(Repository, NullLogger<KlusSchrappenHandler>.Instance).HandleAsync(new KlusSchrappen { KlusId = id });

        await StarterlijstAsync(Data("Matras keren", 84, ruimte: "Slaapkamer"));

        overzichten.Alle.Should().ContainSingle().Which.Geschrapt.Should().BeTrue();
    }

    [Test]
    public async Task the_starter_list_never_tops_up_a_housemates_list()
    {
        using var klok = Clock.SetTimeForCurrentContext(() => Nu);

        await StarterlijstAsync(Huishouden(GebruikerId.Next(), GebruikerId.Next()), Data("Stofzuigen"));

        overzichten.Alle.Should().BeEmpty();
        profielen.Profiel.StarterlijstToegepast.Should().BeFalse();
    }

    [Test]
    public async Task a_starter_list_applied_in_full_is_left_alone()
    {
        using var klok = Clock.SetTimeForCurrentContext(() => Nu);
        await StarterlijstAsync(Data("Stofzuigen"));

        await StarterlijstAsync(Data("Stofzuigen"), Data("Nieuw in de lijst"));

        overzichten.Alle.Should().ContainSingle().Which.Naam.Should().Be("Stofzuigen");
    }

    private Task<Result> StarterlijstAsync(params Klus.Data[] klussen)
        => StarterlijstAsync(Huishouden(GebruikerId.Next()), klussen);

    private Task<Result> StarterlijstAsync(HuidigHuishouden huishouden, params Klus.Data[] klussen)
        => new StarterlijstAanvullenHandler(huishouden, Repository, overzichten, profielen, NullLogger<StarterlijstAanvullenHandler>.Instance)
            .HandleAsync(new StarterlijstAanvullen { Klussen = klussen });

    private static HuidigHuishouden Huishouden(GebruikerId gebruiker, GebruikerId? lijst = null)
    {
        var huishouden = new HuidigHuishouden();
        huishouden.Kiezen(gebruiker, lijst ?? gebruiker);
        return huishouden;
    }

    private async Task<KlusId> ToevoegenAsync(Klus.Data data, DateTime laatstGedaan)
    {
        var klus = NieuweKlus(data, laatstGedaan);
        (await Repository.OpslaanAsync(klus)).IsValid.Should().BeTrue();
        return klus.Id;
    }

    private async Task<Keuze> VolgendeAsync()
        => (await new VolgendeKlusOphalenHandler(alleen, overzichten, sessies, profielen, vasthoudingen, gebruikers).HandleAsync(new VolgendeKlusOphalen())).Value;
}
