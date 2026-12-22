using GemberMarket.Core.Content;

namespace GemberMarket.Presentation.World.Rules;

/// <content>Loads and checks what a stretch of country has besides its map.</content>
internal static partial class KitLoader
{
    private static CountryRule LoadCountry(IContentSource source, SizeRule size, List<string> problems)
    {
        if (size.Country.Length == 0 || !TryRead<CountryRule>(source, size.Country, problems, out var country))
        {
            return CountryRule.None;
        }

        Check(size.Country, country, problems);
        return country;
    }

    private static void Check(string file, CountryRule country, List<string> problems)
    {
        Require(IsId(country.Id) && file.EndsWith($"/{country.Id}.json", StringComparison.Ordinal), $"{file}: id '{country.Id}' doesn't match the file name", problems);
        Require(country.Land is <= 0 and > -20 && country.Water < country.Land - 0.5 && country.Water > -30, $"{file}: land must be -20-0 m and water at least half a metre lower", problems);
        var fields = country.Fields;
        Require(fields.Width > 5 && fields.Length > 5 && fields.Ditch >= 0 && fields.Ditch < fields.Width / 2, $"{file}: fields need a width, a length and a ditch narrower than half the width, or 0 for none", problems);
        Require(fields.Wild is >= 0 and <= 0.5 && fields.Crops >= 0 && fields.Bulbs >= 0 && fields.Crops + fields.Bulbs <= 1, $"{file}: fields.wild must be 0-0.5, and crops and bulbs chances that are at most 1 together", problems);
        foreach (var basin in country.Basins)
        {
            Outline($"{file}: basins", basin.Outline, problems);
            Require(basin.Level < country.Land && basin.Level > country.Water, $"{file}: basins: level must be between the land's and the water's", problems);
        }

        foreach (var bank in country.Banks)
        {
            Line($"{file}: banks", bank.Line, 2, problems);
            Require(bank.Half > 0 && bank.Slope > 0, $"{file}: banks need a half width and a slope", problems);
        }

        country.Tracks.ToList().ForEach(t => Line($"{file}: tracks", t, 2, problems));
        country.Woods.ToList().ForEach(w => Outline($"{file}: woods", w.Outline, problems));
        Require(country.Woods.All(w => w.Kind != WoodKind.None) && country.Rows.All(r => r.Kind != WoodKind.None), $"{file}: woods and rows need a kind", problems);
        foreach (var (name, outlines) in new[] { ("heaths", country.Heaths), ("ponds", country.Ponds), ("clearings", country.Clearings) })
        {
            outlines.ToList().ForEach(o => Outline($"{file}: {name}", o, problems));
        }

        foreach (var row in country.Rows)
        {
            Line($"{file}: rows", row.Line, 2, problems);
            Require(row.Step > 1 && row.Gaps is >= 0 and < 1, $"{file}: rows need a step over 1 m, and gaps is a chance", problems);
        }

        Require(country.Farms.All(f => f.Kind != FarmKind.None), $"{file}: farms need a kind", problems);
        Require(country.Orchards.All(o => o.Width is > 5 and < 1000 && o.Length is > 5 and < 1000), $"{file}: orchards must be 5-1000 m", problems);
        foreach (var at in country.Farms.Select(f => f.At).Concat(country.Orchards.Select(o => o.At)).Concat(country.Mills.Concat(country.Turbines).Concat(country.Lighthouses).Select(m => m.At)))
        {
            Require(at.Count == 2, $"{file}: every at is [x, y]", problems);
        }

        Check(file, country.Railways, country.Trains, problems);
        foreach (var boat in country.Boats)
        {
            Line($"{file}: boats", boat.Line, 2, problems);
            Require(boat.Kind != BoatKind.None && boat.Speed > 0, $"{file}: boats need a kind and a speed", problems);
        }

        foreach (var bridge in country.Bridges)
        {
            Line($"{file}: bridges", bridge.Line, 2, problems);
            Require(bridge.Kind != BigBridgeKind.None && bridge.Half > 1 && bridge.Piers > 5, $"{file}: bridges need a kind, a half width and a distance between the piers", problems);
            Require(bridge.Kind == BigBridgeKind.SteelArch == (bridge.Arch.Count == 2 && bridge.Arch[0] < bridge.Arch[1]), $"{file}: bridges: arch, [from, to], goes with a steel arch, and only with that", problems);
        }
    }

    private static void Check(string file, IReadOnlyList<RailwayRule> railways, IReadOnlyList<TrainRule> trains, List<string> problems)
    {
        foreach (var railway in railways)
        {
            Line($"{file}: railways", railway.Line, 3, problems);
            Require(railway.Over.All(o => o.Count == 2 && o[0] < o[1]), $"{file}: railways: over is a list of [from, to]", problems);
            Require(railway.Level.All(l => l.At > 0 && l.ClosesBefore > 8 && l.OpensAfter >= 0), $"{file}: railways: a level crossing closes more than 8 s before the train", problems);
        }

        foreach (var train in trains)
        {
            Require(train.Railway >= 0 && train.Railway < railways.Count, $"{file}: trains: there is no railway {train.Railway}", problems);
            Require(train.Speed is > 1 and < 90 && train.Cars is >= 2 and <= 12, $"{file}: trains need a speed of 1-90 m/s and 2-12 carriages", problems);
        }
    }

    private static void Line(string at, IReadOnlyList<IReadOnlyList<double>> line, int numbers, List<string> problems) =>
        Require(line.Count >= 2 && line.All(p => p.Count == numbers), $"{at}: a line has at least two points of {numbers} numbers", problems);

    private static void Outline(string at, IReadOnlyList<IReadOnlyList<double>> outline, List<string> problems) =>
        Require(outline.Count >= 3 && outline.All(p => p.Count == 2), $"{at}: an outline has at least three points of two numbers", problems);
}
