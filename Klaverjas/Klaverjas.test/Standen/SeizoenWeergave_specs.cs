using System.Text.Json;
using static Klaverjas.test.TestHelpers.Fixtures;

namespace Klaverjas.test.Standen;

public sealed class SeizoenWeergave_specs
{
    private readonly Speler annie = Lid("Annie de Graaf");
    private readonly Speler kees = Lid("Kees Bakker");
    private readonly Speler joop = Lid("Joop Jansen");
    private readonly Speler bert = Invaller("Bert van Loon");
    private readonly Speler mien = Invaller("Mien Schouten");

    private static readonly DateOnly Oktober19 = new DateOnly(2026, 10, 19);

    private static SeizoenWeergave Seizoen(IEnumerable<Speler> spelers, Instellingen instellingen, params Avond[] avonden)
        => SeizoenWeergave.Van(StandBerekening.Bereken(spelers, avonden, instellingen, 2026), instellingen);

    [Test]
    public void the_columns_run_from_the_first_evening_to_the_latest_with_the_free_evenings()
    {
        var instellingen = Standaard with { GeenSpeelavonden = [new GeenSpeelavond { Datum = Wk46, Reden = "Feest" }] };

        var seizoen = Seizoen([annie], instellingen, Avond(Oktober19, Speelt(annie, 4000)), Avond(Wk47, Speelt(annie, 4500)));

        seizoen.Kolommen.Select(k => k.Datum).Should().Equal(
            Oktober19, new DateOnly(2026, 10, 26), Wk45, Wk46, Wk47);
        seizoen.Kolommen.Select(k => (k.Vrij, k.IsGespeeld)).Should().Equal(
            (string.Empty, true), (string.Empty, false), (string.Empty, false), ("Feest", false), (string.Empty, true));
    }

    [Test]
    public void the_members_are_by_surname_with_their_season_totals()
    {
        var seizoen = Seizoen(
            [annie, kees],
            Standaard,
            Avond(Oktober19, Speelt(annie, 5000, pitten: 2), Speelt(kees, 4000, pitten: 1)),
            Avond(Wk47, Speelt(annie, 4500), Afwezig(kees)));

        seizoen.Leden.Select(r => (r.Naam, r.Punten, r.Pitten)).Should().Equal(
            ("Kees Bakker", 4000 + Standaard.PuntenAfwezig, 1), ("Annie de Graaf", 9500, 2));
    }

    [Test]
    public void the_points_sheet_puts_the_most_season_points_first_and_equal_points_by_surname()
    {
        var seizoen = Seizoen(
            [annie, kees, joop],
            Standaard,
            Avond(Oktober19, Speelt(joop, 4000), Speelt(annie, 5000), Speelt(kees, 4000)));

        seizoen.LedenOpPunten().Select(r => r.Naam).Should().Equal("Annie de Graaf", "Kees Bakker", "Joop Jansen");
        seizoen.Leden.Select(r => r.Naam).Should().Equal("Kees Bakker", "Annie de Graaf", "Joop Jansen");
    }

    [Test]
    public void the_pits_sheet_puts_the_most_season_pits_first_and_equal_pits_by_surname()
    {
        var seizoen = Seizoen(
            [annie, kees, joop],
            Standaard,
            Avond(Oktober19, Speelt(joop, 4000, pitten: 1), Speelt(annie, 5000, pitten: 1), Speelt(kees, 3000, pitten: 3)));

        seizoen.LedenOpPitten().Select(r => r.Naam).Should().Equal("Kees Bakker", "Annie de Graaf", "Joop Jansen");
    }

    [Test]
    public void sorting_by_total_leaves_what_goes_online_as_it_was()
    {
        var seizoen = Seizoen(
            [annie, kees],
            Standaard,
            Avond(Oktober19, Speelt(annie, 5000), Speelt(kees, 4000)));
        var voor = JsonSerializer.Serialize(seizoen);

        seizoen.LedenOpPunten();
        seizoen.LedenOpPitten();

        JsonSerializer.Serialize(seizoen).Should().Be(voor).And.NotContain("LedenOp");
    }

    [Test]
    public void the_cells_carry_points_pits_the_evenings_place_and_absence()
    {
        var seizoen = Seizoen(
            [annie, kees],
            Standaard,
            Avond(Oktober19, Speelt(annie, 5000, pitten: 2), Speelt(kees, 4000, pitten: 1)),
            Avond(Wk47, Speelt(annie, 4500), Afwezig(kees)));
        var laatste = seizoen.Kolommen.Count - 1;

        var annieRij = seizoen.Leden.Single(r => r.Naam == "Annie de Graaf");
        annieRij.Cel(0).Should().Match<SeizoenCel>(c => c.Status == Status.Speelt && c.Punten == 5000 && c.Pitten == 2 && c.Plaats == 1);
        annieRij.Cel(1).IsLeeg.Should().BeTrue();
        seizoen.Leden.Single(r => r.Naam == "Kees Bakker").Cel(laatste).Should().Match<SeizoenCel>(c => c.IsAfwezig && c.Punten == Standaard.PuntenAfwezig);
    }

    [Test]
    public void a_substitute_is_listed_when_they_played_any_evening_of_the_season()
    {
        var seizoen = Seizoen(
            [annie, bert, mien],
            Standaard,
            Avond(Oktober19, Speelt(annie, 4000), Speelt(bert, 5000, pitten: 3)),
            Avond(Wk47, Speelt(annie, 4000)));

        seizoen.Invallers.Should().ContainSingle().Which.Should().Match<SeizoenRegel>(r => r.Naam == "Bert van Loon" && r.Cel(0).Pitten == 3);
        seizoen.Leden.Should().ContainSingle().Which.Naam.Should().Be("Annie de Graaf");
    }

    [Test]
    public void a_season_without_an_evening_is_empty()
    {
        Seizoen([annie], Standaard).IsLeeg.Should().BeTrue();
    }
}
