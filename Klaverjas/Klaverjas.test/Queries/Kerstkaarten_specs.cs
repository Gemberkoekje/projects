using Klaverjas.application.Queries;
using static Klaverjas.test.TestHelpers.Fixtures;

namespace Klaverjas.test.Queries;

/// <summary>Dad's Christmas cards for the members (2026-12-15, D20).</summary>
public sealed class Kerstkaarten_specs
{
    private readonly Speler annie = Lid("Annie de Graaf");
    private readonly Speler kees = Lid("Kees Bakker");
    private readonly Speler joop = Lid("Joop Jansen");
    private readonly Speler bert = Invaller("Bert van Loon");

    private static Task<Result<Kerstkaarten>> Ophalen(IEnumerable<Speler> spelers, Instellingen instellingen, params Avond[] avonden)
        => new KerstkaartenOphalenHandler(
            new InMemoryAvondStore(avonden),
            new InMemorySpelerStore([.. spelers]),
            new InMemoryInstellingenStore(instellingen))
            .HandleAsync(new KerstkaartenOphalen());

    [Test]
    public async Task every_member_gets_a_card_in_order_of_place_with_the_place_on_pits()
    {
        var kaarten = (await Ophalen(
            [annie, kees, joop],
            Standaard,
            Avond(Wk46, Speelt(annie, 5000, pitten: 1), Speelt(kees, 4000, pitten: 3), Speelt(joop, 4500, pitten: 2)),
            Avond(Wk47, Speelt(annie, 4800), Speelt(kees, 4100), Speelt(joop, 4400)))).Value;

        kaarten.Lijst.Select(k => (k.Naam, k.Plaats, k.Punten, k.PlaatsPitten, k.Pitten)).Should().Equal(
            ("Annie de Graaf", 1, 9800, 3, 1),
            ("Joop Jansen", 2, 8900, 2, 2),
            ("Kees Bakker", 3, 8100, 1, 3));
    }

    [Test]
    public async Task equal_totals_share_a_place_as_on_the_standings()
    {
        var kaarten = (await Ophalen(
            [annie, kees, joop],
            Standaard,
            Avond(Wk47, Speelt(annie, 5000, pitten: 1), Speelt(kees, 4000, pitten: 1), Speelt(joop, 4000)))).Value;

        kaarten.Lijst.Select(k => (k.Naam, k.Plaats, k.PlaatsPitten)).Should().Equal(
            ("Annie de Graaf", 1, 1),
            ("Kees Bakker", 2, 1),
            ("Joop Jansen", 2, 3));
    }

    [Test]
    public async Task a_substitute_gets_no_card()
    {
        var kaarten = (await Ophalen([annie, bert], Standaard, Avond(Wk47, Speelt(annie, 4000), Speelt(bert, 6000)))).Value;

        kaarten.Lijst.Should().ContainSingle().Which.Naam.Should().Be("Annie de Graaf");
    }

    [Test]
    public async Task the_next_card_evening_is_next_years_first_club_evening()
    {
        var instellingen = Standaard with { GeenSpeelavonden = [new GeenSpeelavond { Datum = new DateOnly(2027, 01, 04), Reden = "Nieuwjaar" }] };

        var kaarten = (await Ophalen([annie], instellingen, Avond(Wk47, Speelt(annie, 4000)))).Value;

        kaarten.Should().Match<Kerstkaarten>(k =>
            k.Jaar == 2026 && k.LaatsteAvond == Wk47 && k.VolgendeAvond == new DateOnly(2027, 01, 11) && k.Club == "De Samenspelers");
    }

    [Test]
    public async Task without_an_evening_there_is_no_card()
    {
        (await Ophalen([annie], Standaard)).Value.IsLeeg.Should().BeTrue();
    }
}
