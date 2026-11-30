using Kluskat.WebApp.Kat;

namespace Kluskat.test.Web;

public sealed class DierSprite_specs
{
    private static readonly Dier[] Dieren = [Dier.Kat, Dier.Konijn];

    [TestCaseSource(nameof(Dieren))]
    public void every_row_of_the_sprite_is_the_same_width(Dier dier)
    {
        DierSprite.Van(dier).Basis.Should().AllSatisfy(rij => rij.Should().HaveLength(DierSprite.Breedte));
    }

    [Test]
    public void the_cat_and_the_rabbit_share_one_canvas()
    {
        DierSprite.Konijn.Basis.Should().HaveCount(DierSprite.Kat.Basis.Count);
    }

    [TestCaseSource(nameof(Dieren))]
    public void every_row_of_a_layer_is_the_same_width(Dier dier)
    {
        var tekening = DierSprite.Van(dier);
        var lagen = tekening.Jong.Concat(tekening.Volwassen).Concat(tekening.Majesteit).Concat(tekening.Glans)
            .Concat(tekening.Accessoires.Values.SelectMany(l => l)).Append(tekening.BlijeMond);

        lagen.Should().AllSatisfy(laag => laag.Rijen.Select(r => r.Length).Distinct().Should().ContainSingle());
    }

    [TestCaseSource(nameof(Dieren))]
    public void only_the_sitting_animal_blinks(Dier dier)
    {
        DierSprite.Svg(dier, KatHouding.Zit).Should().Contain("kat-knipper");
        DierSprite.Svg(dier, KatHouding.Blij).Should().NotContain("kat-knipper");
        DierSprite.Svg(dier, KatHouding.Slaap).Should().NotContain("kat-knipper");
    }

    [TestCaseSource(nameof(Dieren))]
    public void every_combination_of_pose_form_and_accessory_renders(Dier dier)
    {
        var combinaties =
            from houding in new[] { KatHouding.Zit, KatHouding.Blij, KatHouding.Slaap }
            from vorm in new[] { KatVorm.Kitten, KatVorm.Kat, KatVorm.Majesteit }
            from accessoire in Enum.GetValues<Accessoire>()
            select DierSprite.Svg(dier, houding, vorm, accessoire);

        combinaties.Should().AllSatisfy(svg => svg.Should().StartWith("<svg").And.EndWith("</svg>"));
    }

    [TestCaseSource(nameof(Dieren))]
    public void every_accessory_adds_pixels(Dier dier)
    {
        var kaal = DierSprite.Svg(dier, KatHouding.Zit);

        Enum.GetValues<Accessoire>().Where(a => a != Accessoire.None)
            .Should().AllSatisfy(a => DierSprite.Svg(dier, KatHouding.Zit, KatVorm.Kat, a).Should().NotBe(kaal));
    }

    [TestCase(KatVorm.Kitten, "kat-kitten")]
    [TestCase(KatVorm.Kat, "kat-volwassen")]
    [TestCase(KatVorm.Majesteit, "kat-majesteit")]
    public void the_form_sets_the_size_class(KatVorm vorm, string klasse)
    {
        DierSprite.Svg(Dier.Konijn, KatHouding.Zit, vorm).Should().Contain(klasse);
    }

    [TestCaseSource(nameof(Dieren))]
    public void only_the_majesty_sparkles(Dier dier)
    {
        DierSprite.Svg(dier, KatHouding.Zit, KatVorm.Majesteit).Should().Contain("kat-glans");
        DierSprite.Svg(dier, KatHouding.Zit, KatVorm.Kat).Should().NotContain("kat-glans");
    }

    [Test]
    public void a_young_rabbit_has_shorter_ears()
    {
        DierSprite.Svg(Dier.Konijn, KatHouding.Zit, KatVorm.Kitten).Should().NotContain("y=\"0\"");
        DierSprite.Svg(Dier.Konijn, KatHouding.Zit, KatVorm.Kat).Should().Contain("y=\"0\"");
    }

    [Test]
    public void not_chosen_draws_the_cat()
    {
        DierSprite.Svg(Dier.None, KatHouding.Zit).Should().Be(DierSprite.Svg(Dier.Kat, KatHouding.Zit));
    }

    [TestCase(Dier.Kat, "0 0 22 13")]
    [TestCase(Dier.Konijn, "0 0 23 16")]
    public void the_head_is_a_crop_of_the_sprite(Dier dier, string kader)
    {
        DierSprite.Kopje(dier).ToString().Should().Contain($"viewBox=\"{kader}\"").And.Contain("kopje");
    }
}
