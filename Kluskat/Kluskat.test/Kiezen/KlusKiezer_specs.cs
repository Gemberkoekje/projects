using static Kluskat.test.TestHelpers.Fixtures;

namespace Kluskat.test.Kiezen;

public sealed class KlusKiezer_specs
{
    [Test]
    public void a_klus_done_before_is_ranked_by_its_own_interval()
    {
        // A weekly klus three days late is further behind than a yearly klus thirty days late.
        var wekelijks = Overzicht("Stofzuigen", dagen: 7, dagenGeleden: 10, keerGedaan: 1);
        var jaarlijks = Overzicht("Gordijnen", dagen: 365, dagenGeleden: 395, keerGedaan: 1);

        var keuze = KlusKiezer.Kies([jaarlijks, wekelijks], new Sessie(), Nu, vooruit: false);

        keuze.Uitkomst.Should().Be(KeuzeUitkomst.Klus);
        keuze.Klus.Should().Be(wekelijks, because: "10/7 intervals behind beats 395/365");
    }

    [Test]
    public void a_klus_never_done_counts_as_weekly_until_its_first_gedaan()
    {
        // Neither was ever done in the app, so both count as weekly: due 30 days beats due 3 days.
        var wekelijks = Overzicht("Stofzuigen", dagen: 7, dagenGeleden: 10);
        var jaarlijks = Overzicht("Gordijnen", dagen: 365, dagenGeleden: 395);

        var keuze = KlusKiezer.Kies([wekelijks, jaarlijks], new Sessie(), Nu, vooruit: false);

        keuze.Klus.Should().Be(jaarlijks);
    }

    [Test]
    public void a_klus_never_done_comes_before_a_weekly_klus_comes_round_again()
    {
        // The live case of 2026-11-17: kitchen vacuuming (done 19 days ago) came back while the WC,
        // due for 19 days but never done in the app, had never been offered. Relative to its own
        // interval the vacuuming was further behind (2.7 against 2.4), but nobody knew when the WC
        // was last cleaned; as a weekly klus it is 3.7 behind.
        var stofzuigen = Overzicht("Stofzuigen", dagen: 7, dagenGeleden: 19, keerGedaan: 1);
        var wc = Overzicht("WC schoonmaken", dagen: 14, dagenGeleden: 33);

        var keuze = KlusKiezer.Kies([stofzuigen, wc], new Sessie(), Nu, vooruit: false);

        keuze.Klus.Should().Be(wc);
    }

    [Test]
    public void once_done_a_klus_keeps_its_own_interval()
    {
        // The same two, but the WC was cleaned once: now it waits its turn by its fortnightly interval.
        var stofzuigen = Overzicht("Stofzuigen", dagen: 7, dagenGeleden: 19, keerGedaan: 1);
        var wc = Overzicht("WC schoonmaken", dagen: 14, dagenGeleden: 33, keerGedaan: 1);

        var keuze = KlusKiezer.Kies([wc, stofzuigen], new Sessie(), Nu, vooruit: false);

        keuze.Klus.Should().Be(stofzuigen, because: "19/7 intervals behind beats 33/14");
    }

    [Test]
    public void never_offers_a_klus_that_is_not_due()
    {
        var keuze = KlusKiezer.Kies([Overzicht("Stofzuigen", dagen: 7, dagenGeleden: 3)], new Sessie(), Nu, vooruit: false);

        keuze.Uitkomst.Should().Be(KeuzeUitkomst.NiksTeDoen);
    }

    [Test]
    public void hides_a_skipped_klus_and_offers_the_next_one()
    {
        var eerste = Overzicht("Stofzuigen", dagen: 7, dagenGeleden: 14);
        var tweede = Overzicht("Dweilen", dagen: 7, dagenGeleden: 8);
        var sessie = new Sessie().NaOverslaan(eerste, OverslaanReden.GeenZin, Nu);

        var keuze = KlusKiezer.Kies([eerste, tweede], sessie, Nu, vooruit: false);

        keuze.Klus.Should().Be(tweede);
    }

    [Test]
    public void brings_a_skipped_klus_back_first_once_the_window_wears_off()
    {
        var eerste = Overzicht("Stofzuigen", dagen: 7, dagenGeleden: 14);
        var tweede = Overzicht("Dweilen", dagen: 7, dagenGeleden: 8);
        var later = Nu.Add(Sessie.Levensduur).AddMinutes(1);
        var sessie = new Sessie().NaOverslaan(eerste, OverslaanReden.GeenZin, Nu).Actueel(later);

        var keuze = KlusKiezer.Kies([eerste, tweede], sessie, later, vooruit: false);

        keuze.Klus.Should().Be(eerste);
    }

    [Test]
    public void says_everything_was_skipped_rather_than_nothing_to_do()
    {
        var enige = Overzicht("Stofzuigen", dagen: 7, dagenGeleden: 14);
        var sessie = new Sessie().NaOverslaan(enige, OverslaanReden.GeenZin, Nu);

        var keuze = KlusKiezer.Kies([enige], sessie, Nu, vooruit: false);

        keuze.Uitkomst.Should().Be(KeuzeUitkomst.AllesOvergeslagen);
    }

    [Test]
    public void geen_tijd_on_a_middel_klus_only_offers_klein_ones_after()
    {
        var middel = Overzicht("Oven", dagen: 14, dagenGeleden: 40, Grootte.Middel);
        var groot = Overzicht("Ramen", dagen: 84, dagenGeleden: 400, Grootte.Groot);
        var klein = Overzicht("Deurknop", dagen: 14, dagenGeleden: 15, Grootte.Klein);
        var sessie = new Sessie().NaOverslaan(middel, OverslaanReden.GeenTijd, Nu);

        var keuze = KlusKiezer.Kies([middel, groot, klein], sessie, Nu, vooruit: false);

        keuze.Klus.Should().Be(klein);
        keuze.KleinGehouden.Should().BeTrue();
    }

    [Test]
    public void ignores_geschrapte_klussen()
    {
        var geschrapt = Overzicht("Weg", dagen: 7, dagenGeleden: 100) with { Geschrapt = true };

        var keuze = KlusKiezer.Kies([geschrapt], new Sessie(), Nu, vooruit: false);

        keuze.Uitkomst.Should().Be(KeuzeUitkomst.NiksTeDoen);
    }

    [Test]
    public void getting_ahead_offers_the_klus_closest_to_due()
    {
        var bijna = Overzicht("Stofzuigen", dagen: 7, dagenGeleden: 6);
        var vers = Overzicht("Dweilen", dagen: 14, dagenGeleden: 1);

        var keuze = KlusKiezer.Kies([vers, bijna], new Sessie(), Nu, vooruit: true);

        keuze.Klus.Should().Be(bijna);
        keuze.Vooruit.Should().BeTrue();
    }

    [Test]
    public void breaks_ties_with_the_smaller_klus()
    {
        var groot = Overzicht("Ramen", dagen: 7, dagenGeleden: 14, Grootte.Groot);
        var klein = Overzicht("Deurknop", dagen: 7, dagenGeleden: 14, Grootte.Klein);

        var keuze = KlusKiezer.Kies([groot, klein], new Sessie(), Nu, vooruit: false);

        keuze.Klus.Should().Be(klein);
    }

    [Test]
    public void one_at_a_time_offers_only_the_most_urgent_klus()
    {
        var klein = Overzicht("Deurknop", dagen: 7, dagenGeleden: 20, Grootte.Klein);
        var middel = Overzicht("Oven", dagen: 14, dagenGeleden: 40, Grootte.Middel);

        var keuze = KlusKiezer.Kies([klein, middel], new Sessie(), Nu, vooruit: false);

        keuze.Opties.Should().ContainSingle().Which.Klus.Should().Be(keuze.Klus);
        keuze.IsKeuze.Should().BeFalse();
    }

    [Test]
    public void laat_me_kiezen_offers_the_most_urgent_klus_of_each_size_smallest_first()
    {
        var groot = Overzicht("Ramen", dagen: 84, dagenGeleden: 400, Grootte.Groot);
        var middel = Overzicht("Oven", dagen: 14, dagenGeleden: 40, Grootte.Middel);
        var kleinEerst = Overzicht("Deurknop", dagen: 7, dagenGeleden: 20, Grootte.Klein);
        var kleinLater = Overzicht("Spiegel", dagen: 7, dagenGeleden: 8, Grootte.Klein);

        var keuze = KlusKiezer.Kies([groot, kleinLater, middel, kleinEerst], new Sessie(), Nu, vooruit: false, KlusKiezer.AantalOpties);

        keuze.Opties.Select(o => o.Klus).Should().Equal(kleinEerst, middel, groot);
        keuze.Klus.Should().Be(groot, because: "the one klus at a time stays the most urgent");
        keuze.IsKeuze.Should().BeTrue();
    }

    [Test]
    public void laat_me_kiezen_fills_up_with_the_next_most_urgent_when_a_size_is_missing()
    {
        var a = Overzicht("Deurknop", dagen: 7, dagenGeleden: 30, Grootte.Klein);
        var b = Overzicht("Spiegel", dagen: 7, dagenGeleden: 20, Grootte.Klein);
        var c = Overzicht("Kraan", dagen: 7, dagenGeleden: 10, Grootte.Klein);
        var middel = Overzicht("Oven", dagen: 14, dagenGeleden: 15, Grootte.Middel);

        var keuze = KlusKiezer.Kies([c, middel, b, a], new Sessie(), Nu, vooruit: false, KlusKiezer.AantalOpties);

        keuze.Opties.Select(o => o.Klus).Should().Equal(a, b, middel);
    }

    [Test]
    public void laat_me_kiezen_leaves_out_skipped_klussen_and_keeps_the_size_cap()
    {
        var overgeslagen = Overzicht("Deurknop", dagen: 7, dagenGeleden: 30, Grootte.Klein);
        var groot = Overzicht("Ramen", dagen: 84, dagenGeleden: 400, Grootte.Groot);
        var middel = Overzicht("Oven", dagen: 14, dagenGeleden: 40, Grootte.Middel);
        var klein = Overzicht("Spiegel", dagen: 7, dagenGeleden: 8, Grootte.Klein);
        var sessie = new Sessie()
            .NaOverslaan(overgeslagen, OverslaanReden.GeenZin, Nu)
            .NaOverslaan(groot, OverslaanReden.GeenTijd, Nu);

        var keuze = KlusKiezer.Kies([overgeslagen, groot, middel, klein], sessie, Nu, vooruit: false, KlusKiezer.AantalOpties);

        keuze.Opties.Select(o => o.Klus).Should().Equal(klein, middel);
        keuze.KleinGehouden.Should().BeTrue();
    }

    [Test]
    public void laat_me_kiezen_while_getting_ahead_marks_what_is_not_due_yet()
    {
        var aanDeBeurt = Overzicht("Deurknop", dagen: 7, dagenGeleden: 8, Grootte.Klein);
        var bijna = Overzicht("Oven", dagen: 14, dagenGeleden: 13, Grootte.Middel);

        var keuze = KlusKiezer.Kies([bijna, aanDeBeurt], new Sessie(), Nu, vooruit: true, KlusKiezer.AantalOpties);

        keuze.Opties.Should().HaveCount(2);
        keuze.Opties.Single(o => o.Klus == aanDeBeurt).Vooruit.Should().BeFalse();
        keuze.Opties.Single(o => o.Klus == bijna).Vooruit.Should().BeTrue();
    }

    [Test]
    public void a_klus_held_for_a_housemate_is_passed_over()
    {
        var urgent = Overzicht("Stofzuigen", dagen: 7, dagenGeleden: 20);
        var later = Overzicht("WC schoonmaken", dagen: 7, dagenGeleden: 9);

        var keuze = KlusKiezer.Kies([urgent, later], new Sessie(), Nu, vooruit: false, 1, Bezig(urgent));

        keuze.Klus.Should().Be(later);
        keuze.BezigDoor.Should().BeEmpty();
    }

    [Test]
    public void when_only_held_klussen_are_left_one_is_offered_with_the_housemates_name()
    {
        var urgent = Overzicht("Stofzuigen", dagen: 7, dagenGeleden: 20);
        var nietAanDeBeurt = Overzicht("Ramen", dagen: 84, dagenGeleden: 3);

        var keuze = KlusKiezer.Kies([urgent, nietAanDeBeurt], new Sessie(), Nu, vooruit: false, 1, Bezig(urgent));

        keuze.Klus.Should().Be(urgent);
        keuze.BezigDoor.Should().Be("Noor");
    }

    [Test]
    public void laat_me_kiezen_leaves_out_what_is_held_for_a_housemate()
    {
        var klein = Overzicht("Deurknop", dagen: 7, dagenGeleden: 20, Grootte.Klein);
        var middel = Overzicht("Oven", dagen: 14, dagenGeleden: 40, Grootte.Middel);
        var groot = Overzicht("Ramen", dagen: 84, dagenGeleden: 400, Grootte.Groot);
        var nogEen = Overzicht("Spiegel", dagen: 7, dagenGeleden: 8, Grootte.Klein);

        var keuze = KlusKiezer.Kies([klein, middel, groot, nogEen], new Sessie(), Nu, vooruit: false, KlusKiezer.AantalOpties, Bezig(klein, groot));

        keuze.Opties.Select(o => o.Klus).Should().Equal(nogEen, middel);
        keuze.Opties.Should().AllSatisfy(o => o.BezigDoor.Should().BeEmpty());
    }

    [Test]
    public void getting_ahead_also_passes_over_a_held_klus()
    {
        var bijna = Overzicht("Stofzuigen", dagen: 7, dagenGeleden: 6);
        var vers = Overzicht("Dweilen", dagen: 14, dagenGeleden: 1);

        var keuze = KlusKiezer.Kies([bijna, vers], new Sessie(), Nu, vooruit: true, 1, Bezig(bijna));

        keuze.Klus.Should().Be(vers);
    }

    private static Dictionary<Guid, string> Bezig(params KlusOverzicht[] klussen)
        => klussen.ToDictionary(k => k.Id, _ => "Noor");
}
