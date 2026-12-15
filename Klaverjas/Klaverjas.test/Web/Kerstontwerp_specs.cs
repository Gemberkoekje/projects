using System.IO;
using Klaverjas.WebApp;

namespace Klaverjas.test.Web;

/// <summary>Every Christmas card its own, on the same light green (D20).</summary>
public sealed class Kerstontwerp_specs
{
    [Test]
    public void no_two_of_the_first_24_cards_are_the_same()
    {
        var ontwerpen = Enumerable.Range(0, 24).Select(Kerstontwerp.Voor).ToList();

        ontwerpen.Should().OnlyHaveUniqueItems();
    }

    [Test]
    public void neighbours_never_share_a_back_or_a_front_bottom()
    {
        var paren = Enumerable.Range(0, 30).Select(i => (Kerstontwerp.Voor(i), Kerstontwerp.Voor(i + 1)));

        paren.Should().AllSatisfy(p =>
        {
            p.Item1.Achterkant.Should().NotBe(p.Item2.Achterkant);
            p.Item1.Onderkant.Should().NotBe(p.Item2.Onderkant);
        });
    }

    [Test]
    public void the_top_3_get_gold_silver_and_bronze_and_nobody_else_does()
    {
        Enumerable.Range(0, 3).Select(i => Kerstontwerp.Voor(i).Accent).Should().Equal(0, 1, 2);
        Enumerable.Range(3, 40).Select(i => Kerstontwerp.Voor(i).Accent).Should().AllSatisfy(a => a.Should().BeInRange(3, Kerstontwerp.Accenten.Count - 1));
    }

    [Test]
    public void every_drawing_is_in_the_web_root()
    {
        var map = Path.Combine(WebMap(), "wwwroot", "img", "kerst");
        var namen = Kerstontwerp.Achterkanten.SelectMany(a => a.Tekeningen).Concat(Kerstontwerp.Onderkanten).Select(t => t.Naam).Distinct();

        namen.Should().AllSatisfy(n => File.Exists(Path.Combine(map, $"{n}.svg")).Should().BeTrue(n));
    }

    [Test]
    public void the_rosettes_edge_is_18_petals_in_svg_numbers()
    {
        Kerstontwerp.RozetBlaadjes.Should().HaveCount(18);
        Kerstontwerp.RozetBlaadjes[0].Should().Be(new Blaadje { X = "22", Y = "0" });
        Kerstontwerp.RozetBlaadjes.Should().AllSatisfy(b => (b.X + b.Y).Should().NotContain(","));
    }

    [Test]
    public void the_next_card_evening_is_written_as_on_dads_card()
    {
        Weergave.Streepjes(new DateOnly(2027, 01, 04)).Should().Be("4-1-2027");
    }

    private static string WebMap()
    {
        var map = new DirectoryInfo(AppContext.BaseDirectory);

        while (map is not null && !Directory.Exists(Path.Combine(map.FullName, "Klaverjas.WebApp")))
        {
            map = map.Parent;
        }

        return Path.Combine(map?.FullName ?? throw new DirectoryNotFoundException("Klaverjas.WebApp"), "Klaverjas.WebApp");
    }
}
