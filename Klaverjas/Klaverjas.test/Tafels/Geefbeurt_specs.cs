using Klaverjas.core.Tafels;

namespace Klaverjas.test.Tafels;

public sealed class Geefbeurt_specs
{
    // The arrows on Dad's own form (sheet 16p4ta), read from his workbook: Gever left, up, right, down; Speler up,
    // right, down, left.
    [TestCase(1, Plek.Links, Plek.Overkant)]
    [TestCase(2, Plek.Overkant, Plek.Rechts)]
    [TestCase(3, Plek.Rechts, Plek.Schrijver)]
    [TestCase(4, Plek.Schrijver, Plek.Links)]
    public void the_dealer_and_the_player_are_the_ones_dads_arrows_point_at(int spel, Plek gever, Plek speler)
    {
        (Geefbeurt.Gever(spel), Geefbeurt.Speler(spel)).Should().Be((gever, speler));
    }

    [Test]
    public void the_turn_starts_again_every_four_hands()
    {
        foreach (var spel in Enumerable.Range(5, 12))
        {
            (Geefbeurt.Gever(spel), Geefbeurt.Speler(spel)).Should().Be((Geefbeurt.Gever(spel - 4), Geefbeurt.Speler(spel - 4)));
        }
    }

    [Test]
    public void the_player_of_a_hand_deals_the_next_one()
    {
        foreach (var spel in Enumerable.Range(1, 15))
        {
            Geefbeurt.Speler(spel).Should().Be(Geefbeurt.Gever(spel + 1));
        }
    }
}
