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
    public static readonly Color Park = Color.FromHtml("#d4e6c4");

    /// <summary>Built-up areas on the map.</summary>
    public static readonly Color Town = Color.FromHtml("#e6dfd2");

    /// <summary>The casing drawn under every road.</summary>
    public static readonly Color RoadCasing = Color.FromHtml("#b9b0a0");

    /// <summary>Motorways.</summary>
    public static readonly Color Motorway = Color.FromHtml("#e0a03a");

    /// <summary>Main roads.</summary>
    public static readonly Color MainRoad = Color.FromHtml("#f2d27a");

    /// <summary>City and old-town streets.</summary>
    public static readonly Color Street = Color.FromHtml("#ffffff");
}
