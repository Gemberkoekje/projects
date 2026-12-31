using Klaverjas.application.Commands;
using static Klaverjas.test.TestHelpers.Fixtures;

namespace Klaverjas.test.Commands;

/// <summary>"Bijgewerkt op" above the member list: the day something on it changed (D22).</summary>
public sealed class LedenlijstDatum_specs
{
    private static readonly DateOnly Vandaag = new DateOnly(2026, 12, 31);

    private readonly Speler annie = Lid("Annie de Graaf") with { Mobiel = "06-12345678", Bijgewerkt = Wk45 };

    private static async Task<Speler> Aanpassen(Speler speler, Func<SpelerAanpassen, SpelerAanpassen> wijziging)
    {
        var store = new InMemorySpelerStore(speler);
        var command = new SpelerAanpassen
        {
            Id = speler.Id,
            Naam = speler.Naam,
            Soort = speler.Soort,
            Email = speler.Email,
            Telefoon = speler.Telefoon,
            Mobiel = speler.Mobiel,
            Functie = speler.Functie,
            Adres = speler.Adres,
            Verjaardag = speler.Verjaardag,
            DoetMee = speler.DoetMee,
            InStand = speler.InStand,
        };

        using (Clock.SetTimeForCurrentContext(() => new DateTime(2026, 12, 31, 10, 00, 00, DateTimeKind.Utc)))
        {
            (await new SpelerAanpassenHandler(store, NullLogger<SpelerAanpassenHandler>.Instance).HandleAsync(wijziging(command))).IsValid.Should().BeTrue();
        }

        return store.Alle.Single();
    }

    [Test]
    public async Task a_changed_detail_moves_the_date_and_is_kept_without_spaces_at_the_ends()
    {
        var nieuw = await Aanpassen(annie, c => c with { Mobiel = " 06-00112233 ", Functie = " Secretaris " });

        (nieuw.Mobiel, nieuw.Functie, nieuw.Bijgewerkt).Should().Be(("06-00112233", "Secretaris", Vandaag));
    }

    [Test]
    public async Task saving_without_a_change_leaves_the_date()
        => (await Aanpassen(annie, c => c)).Bijgewerkt.Should().Be(Wk45);

    [Test]
    public async Task leaving_the_stand_does_not_change_the_member_list()
        => (await Aanpassen(annie, c => c with { InStand = false })).Bijgewerkt.Should().Be(Wk45);

    [Test]
    public async Task stopping_changes_the_list()
        => (await Aanpassen(annie, c => c with { DoetMee = false })).Bijgewerkt.Should().Be(Vandaag);

    [Test]
    public async Task a_substitutes_new_number_does_not_change_the_list()
        => (await Aanpassen(Invaller("Bert van Loon"), c => c with { Telefoon = "0123-456702" })).Bijgewerkt.Should().Be(DateOnly.MinValue);

    [TestCase("06-12345678")]
    [TestCase("06 1234 5678")]
    [TestCase("+31 6 12345678")]
    [TestCase("0031 6 12345678")]
    public void a_mobile_number_from_the_time_of_one_box_goes_to_the_mobile_box(string nummer)
    {
        var oud = Lid("Kees Bakker") with { Telefoon = nummer };

        oud.MetMobielApart().Should().Be(oud with { Mobiel = nummer, Telefoon = string.Empty });
    }

    [TestCase("0123-456700", "")]
    [TestCase("06-12345678", "06-00112233")]
    [TestCase("", "")]
    public void a_landline_or_a_filled_mobile_box_stays_as_it_is(string telefoon, string mobiel)
    {
        var speler = Lid("Kees Bakker") with { Telefoon = telefoon, Mobiel = mobiel };

        speler.MetMobielApart().Should().Be(speler);
    }
}
