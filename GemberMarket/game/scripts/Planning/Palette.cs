using Godot;

namespace GemberMarket.Presentation.Planning;

/// <summary>The planning view's colours (BUILD_BRIEF §8.1): GemberMarket green and orange, the status colours, and the map's.</summary>
public static class Palette
{
    /// <summary>GemberMarket green: headings, buttons, the vans.</summary>
    public static readonly Color Green = Color.FromHtml("#1F5C4A");

    /// <summary>GemberMarket orange: stores and stops.</summary>
    public static readonly Color Orange = Color.FromHtml("#E8772E");

    /// <summary>Status: fine.</summary>
    public static readonly Color Good = Color.FromHtml("#2F8A57");

    /// <summary>Status: at risk.</summary>
    public static readonly Color Warn = Color.FromHtml("#D9822B");

    /// <summary>Status: failed.</summary>
    public static readonly Color Bad = Color.FromHtml("#D0402F");

    /// <summary>Status "fine" as text: <see cref="Good"/> is under 4.5:1 on the panels.</summary>
    public static readonly Color GoodText = Color.FromHtml("#24704A");

    /// <summary>Status "failed" as text.</summary>
    public static readonly Color BadText = Color.FromHtml("#B23426");

    /// <summary>Body text.</summary>
    public static readonly Color Ink = Color.FromHtml("#1b2a25");

    /// <summary>Secondary text.</summary>
    public static readonly Color Muted = Color.FromHtml("#4a5751");

    /// <summary>The screen's background.</summary>
    public static readonly Color Paper = Color.FromHtml("#eeeae2");

    /// <summary>Panels.</summary>
    public static readonly Color Panel = Color.FromHtml("#fbfaf6");

    /// <summary>Lines between parts.</summary>
    public static readonly Color Rule = Color.FromHtml("#d3ccbd");

    /// <summary>Water on the map.</summary>
    public static readonly Color Water = Color.FromHtml("#aecbe4");

    /// <summary>Parks and fields on the map.</summary>
    public static readonly Color Park = Color.FromHtml("#bcd9a6");

    /// <summary>Built-up areas on the map.</summary>
    public static readonly Color Town = Color.FromHtml("#cfa896");

    /// <summary>Business parks on the map.</summary>
    public static readonly Color BusinessPark = Color.FromHtml("#c9c4b8");

    /// <summary>The open sea.</summary>
    public static readonly Color Sea = Color.FromHtml("#9fc3df");

    /// <summary>The coast's edge.</summary>
    public static readonly Color Coast = Color.FromHtml("#c9cdb4");

    /// <summary>Beaches.</summary>
    public static readonly Color Beach = Color.FromHtml("#f1dfae");

    /// <summary>Height lines.</summary>
    public static readonly Color HeightLine = Color.FromHtml("#8d7a5880");

    /// <summary>Railways and stations.</summary>
    public static readonly Color Railway = Color.FromHtml("#4c4f55");

    /// <summary>Ferries.</summary>
    public static readonly Color Ferry = Color.FromHtml("#3d6f96");

    /// <summary>A planned city.</summary>
    public static readonly Color PlannedCity = Color.FromHtml("#c98f78");

    /// <summary>A planned town.</summary>
    public static readonly Color PlannedTown = Color.FromHtml("#dcb09a");

    /// <summary>A planned village.</summary>
    public static readonly Color PlannedVillage = Color.FromHtml("#e2bfa9");

    /// <summary>The outline and hatching of a planned place.</summary>
    public static readonly Color PlannedPlaceEdge = Color.FromHtml("#a8472f");

    /// <summary>The planned airport.</summary>
    public static readonly Color PlannedAirport = Color.FromHtml("#c9c4dc");

    /// <summary>The planned airport's outline, hatching and runways.</summary>
    public static readonly Color PlannedAirportEdge = Color.FromHtml("#5a4f8a");

    /// <summary>A planned port or factories.</summary>
    public static readonly Color PlannedIndustry = Color.FromHtml("#c6c6c2");

    /// <summary>The outline and hatching of a planned port or factories.</summary>
    public static readonly Color PlannedIndustryEdge = Color.FromHtml("#55585a");

    /// <summary>A planned mall.</summary>
    public static readonly Color PlannedMall = Color.FromHtml("#f0b98e");

    /// <summary>A planned mall's outline and hatching.</summary>
    public static readonly Color PlannedMallEdge = Color.FromHtml("#b5541a");

    /// <summary>Planned greenhouses.</summary>
    public static readonly Color PlannedGreenhouses = Color.FromHtml("#d6e7de");

    /// <summary>The outline and hatching of planned greenhouses.</summary>
    public static readonly Color PlannedGreenhousesEdge = Color.FromHtml("#5b8a86");

    /// <summary>A plot for a distribution centre.</summary>
    public static readonly Color PlannedPlot = Color.FromHtml("#a9cdbd");

    /// <summary>The casing drawn under every road.</summary>
    public static readonly Color RoadCasing = Color.FromHtml("#b9b0a0");

    /// <summary>Motorways.</summary>
    public static readonly Color Motorway = Color.FromHtml("#e0a03a");

    /// <summary>Main roads.</summary>
    public static readonly Color MainRoad = Color.FromHtml("#f2d27a");

    /// <summary>City and old-town streets.</summary>
    public static readonly Color Street = Color.FromHtml("#ffffff");
}
