namespace Klaverjas.test.Standen;

public sealed class Achternaamvolgorde_specs
{
    [TestCase("Kees Bakker", "Kees", "", "Bakker")]
    [TestCase("Annie de Graaf", "Annie", "de", "Graaf")]
    [TestCase("Piet van der Berg", "Piet", "van der", "Berg")]
    [TestCase("Jan Willem Bakker", "Jan Willem", "", "Bakker")]
    [TestCase("  Riet   Mulder ", "Riet", "", "Mulder")]
    [TestCase("Bert", "", "", "Bert")]
    [TestCase("", "", "", "")]
    public void a_name_splits_into_first_name_tussenvoegsel_and_surname(string naam, string voornaam, string tussenvoegsel, string achternaam)
    {
        Achternaamvolgorde.Delen(naam).Should().Be((voornaam, tussenvoegsel, achternaam));
    }

    /// <summary>As in Dad's own member list: the tussenvoegsel does not count, so "van Dijk" is under D.</summary>
    [Test]
    public void names_sort_by_surname_without_the_tussenvoegsel_then_first_name()
    {
        string[] namen = ["Annie de Graaf", "Wim van Dijk", "Kees Bakker", "Bert van Loon", "Anton Bakker", "Riet Mulder"];

        namen.Order(StandBerekening.NaamVolgorde).Should().Equal(
            "Anton Bakker", "Kees Bakker", "Wim van Dijk", "Annie de Graaf", "Bert van Loon", "Riet Mulder");
    }

    [Test]
    public void case_and_accents_follow_dutch_order()
    {
        string[] namen = ["Truus Émond", "Jan de vries", "Kees Ebbers", "Gerrit Vos"];

        namen.Order(StandBerekening.NaamVolgorde).Should().Equal("Kees Ebbers", "Truus Émond", "Gerrit Vos", "Jan de vries");
    }

    [Test]
    public void the_same_surname_and_first_name_fall_back_to_the_tussenvoegsel()
    {
        string[] namen = ["Jan van Berg", "Jan Berg", "Jan van den Berg"];

        namen.Order(StandBerekening.NaamVolgorde).Should().Equal("Jan Berg", "Jan van Berg", "Jan van den Berg");
    }
}
