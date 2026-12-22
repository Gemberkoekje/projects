using GemberMarket.Presentation.World.Geometry;
using GemberMarket.Presentation.World.Rules;
using GemberMarket.StreetLife;
using Godot;

namespace GemberMarket.Presentation.World.Life;

/// <summary>How somebody looks.</summary>
/// <param name="Size">Their height, as a share of 1.75 m.</param>
/// <param name="Coat">The colour of the coat.</param>
/// <param name="Trousers">The colour of the trousers.</param>
/// <param name="Hair">The colour of the hair.</param>
/// <param name="Skin">The colour of the skin.</param>
/// <param name="Bicycle">The colour of the bicycle, for who rides one.</param>
internal sealed record Person(float Size, Color Coat, Color Trousers, Color Hair, Color Skin, Color Bicycle)
{
    // One in so many of the people who walk with somebody is a child.
    private const double ChildChance = 0.3;

    /// <summary>Who a traveller is; the same one always looks the same.</summary>
    /// <param name="rules">The colours to choose from.</param>
    /// <param name="who">The traveller.</param>
    /// <param name="number">Which of the people who walk together.</param>
    /// <returns>How they look.</returns>
    public static Person Of(LifeRules rules, Traveller who, int number)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(who);
        var random = StableRandom.For("person", number, who.Key.ToString(System.Globalization.CultureInfo.InvariantCulture));
        var size = random.Range(0.93, 1.06);
        if (number > 0 && random.Chance(ChildChance))
        {
            size *= random.Range(0.6, 0.78);
        }

        Color Pick(IReadOnlyList<string> colours) => Palette.Shade(Palette.Parse(random.Pick(colours)), random.Range(0.9, 1.1));
        return new Person(size, Pick(rules.Coats), Pick(rules.Trousers), Pick(rules.Hair), Pick(rules.Skin), Pick(rules.Bicycles));
    }
}
