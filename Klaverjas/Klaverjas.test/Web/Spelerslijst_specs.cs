using Klaverjas.WebApp;

namespace Klaverjas.test.Web;

/// <summary>The phone number in Dad's player list, so he can call a substitute (2026-11-26).</summary>
public sealed class Spelerslijst_specs
{
    [TestCase("06-12345678", "0612345678")]
    [TestCase("06 1234 5678", "0612345678")]
    [TestCase(" 0612345678 ", "0612345678")]
    [TestCase("+31 6 12345678", "+31612345678")]
    [TestCase("(0512) 54 32 10", "0512543210")]
    public void a_phone_number_becomes_a_link_to_call(string telefoon, string link)
    {
        Contactgegevens.BelLink(telefoon).Should().Be(link);
    }

    [TestCase("")]
    [TestCase("   ")]
    [TestCase("via zijn dochter")]
    [TestCase("06-12345678 (na 18 uur)")]
    public void without_a_plain_number_there_is_no_link(string telefoon)
    {
        Contactgegevens.BelLink(telefoon).Should().BeEmpty();
    }

    [TestCase("Dorpsstraat 1, 1234 AB Ons Dorp", "Dorpsstraat 1|1234 AB Ons Dorp")]
    [TestCase("Dorpsstraat 1 1234ab Ons Dorp", "Dorpsstraat 1|1234ab Ons Dorp")]
    [TestCase("Dorpsstraat 1, Ons Dorp", "Dorpsstraat 1|Ons Dorp")]
    [TestCase("Dorpsstraat 1", "Dorpsstraat 1")]
    [TestCase("1234 AB Ons Dorp", "1234 AB Ons Dorp")]
    [TestCase("  ", "")]
    public void an_address_reads_as_the_street_and_then_the_town(string adres, string regels)
    {
        string.Join('|', Contactgegevens.Adresregels(adres)).Should().Be(regels);
    }

    [Test]
    public void the_numbers_and_email_addresses_in_dads_text_can_be_tapped()
    {
        const string tekst = "Kunt u niet komen? Zeg het af vóór 17.00 uur bij Theo 06-00 11 22 09, Kees 0123-45 67 01 of per e-mail: afzeggen@voorbeeld.nl.";

        var stukken = Contactgegevens.Stukken(tekst);

        string.Concat(stukken.Select(s => s.Tekst)).Should().Be(tekst);
        stukken.Single(s => s.IsKop).Tekst.Should().Be("Kunt u niet komen?");
        stukken.Where(s => s.Link.Length > 0).Select(s => (s.Tekst, s.Link)).Should().Equal(
            ("06-00 11 22 09", "tel:0600112209"), ("0123-45 67 01", "tel:0123456701"), ("afzeggen@voorbeeld.nl", "mailto:afzeggen@voorbeeld.nl"));
    }

    [TestCase("Wij spelen op 04-01-2027 vanaf 19.30 uur.")]
    [TestCase("Rekening 01234567890123")]
    [TestCase("")]
    public void dates_and_other_numbers_stay_plain_text(string tekst)
    {
        Contactgegevens.Stukken(tekst).Should().NotContain(s => s.IsKop || s.Link.Length > 0);
    }
}
