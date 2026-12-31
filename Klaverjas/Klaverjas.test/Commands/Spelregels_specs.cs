using Klaverjas.application.Commands;
using static Klaverjas.test.TestHelpers.Fixtures;

namespace Klaverjas.test.Commands;

/// <summary>The club's rules on the players' page, which Dad can change himself (D23).</summary>
public sealed class Spelregels_specs
{
    private static Task<Result> Opslaan(InMemoryInstellingenStore store, string tekst)
        => new SpelregelsOpslaanHandler(store, NullLogger<SpelregelsOpslaanHandler>.Instance).HandleAsync(new SpelregelsOpslaan { Tekst = tekst });

    private static Task<Result> Terughalen(InMemoryInstellingenStore store)
        => new SpelregelsTerughalenHandler(store, NullLogger<SpelregelsTerughalenHandler>.Instance).HandleAsync(new SpelregelsTerughalen());

    [Test]
    public void the_clubs_own_rules_are_there_from_the_start()
    {
        var regels = SpelregelsTekst.Lees(Standaard.Spelregels);

        regels.Select(r => r.Nummer).Should().Equal(Enumerable.Range(1, 16).Select(n => n.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        regels.Should().AllSatisfy(r => (r.Kop.Length + r.Delen.Count).Should().BePositive());
    }

    [Test]
    public void a_number_starts_a_rule_and_a_colon_makes_it_a_heading()
    {
        var regels = SpelregelsTekst.Lees("1. Iedereen is op tijd.\r\n\r\n2. Roem:\r\nAlleen in de slag.\r\n");

        regels.Select(r => (r.Nummer, r.Kop, r.Delen.Single().Tekst)).Should().Equal(
            ("1", string.Empty, "Iedereen is op tijd."), ("2", "Roem", "Alleen in de slag."));
    }

    [Test]
    public void points_rows_and_text_stay_in_order_and_rows_together_are_one_table()
    {
        var delen = SpelregelsTekst.Lees("3. Roem:\na. Eerst dit\n- Dan dat\nDrie op een rij = 20 punten\nVier op een rij = 50 punten\nTot slot = gezellig").Single().Delen;

        delen.Select(d => (d.Teken, d.Tekst, d.Waarden.Count)).Should().Equal(
            ("a.", "Eerst dit", 0), ("•", "Dan dat", 0), (string.Empty, string.Empty, 2), (string.Empty, "Tot slot = gezellig", 0));
        delen[2].Waarden[1].Should().Be(new SpelregelWaarde { Naam = "Vier op een rij", Waarde = "50 punten" });
    }

    [Test]
    public void text_above_the_first_rule_is_not_lost()
        => SpelregelsTekst.Lees("Welkom\n1. Op tijd.").Select(r => r.Nummer).Should().Equal(string.Empty, "1");

    [Test]
    public async Task saving_keeps_the_text_before_it_and_it_can_come_back_and_go_again()
    {
        var store = new InMemoryInstellingenStore(Standaard with { Spelregels = "1. Oud" });

        (await Opslaan(store, "1. Nieuw\r\n")).IsValid.Should().BeTrue();
        (store.Huidig.Spelregels, store.Huidig.VorigeSpelregels).Should().Be(("1. Nieuw", "1. Oud"));

        (await Terughalen(store)).IsValid.Should().BeTrue();
        (store.Huidig.Spelregels, store.Huidig.VorigeSpelregels).Should().Be(("1. Oud", "1. Nieuw"));
    }

    [Test]
    public async Task saving_the_same_text_again_keeps_the_real_previous_one()
    {
        var store = new InMemoryInstellingenStore(Standaard with { Spelregels = "1. Nieuw\n2. Twee", VorigeSpelregels = "1. Oud" });

        await Opslaan(store, "1. Nieuw  \r\n2. Twee\r\n");

        store.Huidig.VorigeSpelregels.Should().Be("1. Oud");
    }

    [Test]
    public async Task an_empty_box_does_not_wipe_the_rules()
    {
        var store = new InMemoryInstellingenStore();

        (await Opslaan(store, "  \r\n ")).IsValid.Should().BeFalse();

        store.Huidig.Should().Be(Standaard);
    }

    [Test]
    public async Task without_a_previous_text_there_is_nothing_to_bring_back()
    {
        var store = new InMemoryInstellingenStore();

        (await Terughalen(store)).IsValid.Should().BeFalse();

        store.Huidig.Should().Be(Standaard);
    }
}
