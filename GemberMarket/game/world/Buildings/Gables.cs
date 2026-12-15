using GemberMarket.Presentation.World.Rules;
using Godot;

namespace GemberMarket.Presentation.World.Buildings;

/// <summary>
/// Outlines of Dutch front gables, drawn in a facade's plane above the eaves: u from 0 to the width, v from 0
/// at the eaves to the gable's height. Counter-clockwise, so they extrude cleanly.
/// </summary>
internal static class Gables
{
    /// <summary>The height of the parapet above the eaves on a cornice gable.</summary>
    public const float CorniceParapet = 0.9f;

    /// <summary>How high a gable rises above the eaves for a roof of the given pitch.</summary>
    public static float Height(GableType type, float width, float pitch)
    {
        var roof = width / 2 * (float)Math.Tan(Mathf.DegToRad(pitch));
        return type switch
        {
            GableType.Cornice => CorniceParapet,
            GableType.Neck or GableType.Bell => roof * 1.18f,
            _ => roof,
        };
    }

    /// <summary>The width of the narrow top of a neck, bell or spout gable, where its windows go.</summary>
    public static float NeckWidth(GableType type, float width) => type switch
    {
        GableType.Neck or GableType.Bell => Math.Max(1.7f, 0.42f * width),
        GableType.Spout => Math.Max(1.4f, 0.3f * width),
        _ => width,
    };

    /// <summary>The gable's outline.</summary>
    public static Vector2[] Outline(GableType type, float width, float height) => type switch
    {
        GableType.Step => Step(width, height),
        GableType.Neck => Mirror(width, NeckSide(width, height)),
        GableType.Bell => Mirror(width, BellSide(width, height)),
        GableType.Spout => Mirror(width, SpoutSide(width, height)),
        GableType.Cornice => [new(0, 0), new(width, 0), new(width, height), new(0, height)],
        _ => [new(0, 0), new(width, 0), new(width / 2, height)],
    };

    private static Vector2[] Step(float width, float height)
    {
        var steps = width < 6.2f ? 3 : 4;
        var crown = width / ((2 * steps) + 1);
        var tread = (width - crown) / (2 * steps);
        var rise = height / (steps + 1);
        var points = new List<Vector2> { new(0, 0), new(width, 0) };
        for (var j = 0; j < steps; j++)
        {
            var x = width - (j * tread);
            points.Add(new Vector2(x, rise * (j + 1)));
            points.Add(new Vector2(x - tread, rise * (j + 1)));
        }

        points.Add(new Vector2((width + crown) / 2, height));
        points.Add(new Vector2((width - crown) / 2, height));
        for (var j = steps - 1; j >= 0; j--)
        {
            var x = j * tread;
            points.Add(new Vector2(x + tread, rise * (j + 1)));
            points.Add(new Vector2(x, rise * (j + 1)));
        }

        return points.ToArray();
    }

    // The right half of a neck gable, from the right eave up to the apex: rounded shoulders, an upright neck,
    // a small ledge and a pediment.
    private static List<Vector2> NeckSide(float width, float height)
    {
        var neck = NeckWidth(GableType.Neck, width) / 2;
        var shoulder = Math.Min(1.0f, 0.2f * height);
        var neckFoot = 0.45f * height;
        var pediment = Math.Min(0.8f, 0.16f * height);
        var side = new List<Vector2> { new(width, 0), new(width, shoulder) };
        for (var i = 1; i <= 8; i++)
        {
            var t = i / 8f * Mathf.Pi / 2;
            side.Add(new Vector2(width - (((width / 2) - neck) * (float)Math.Sin(t)), shoulder + ((neckFoot - shoulder) * (1 - (float)Math.Cos(t)))));
        }

        side.Add(new Vector2((width / 2) + neck, height - pediment));
        side.Add(new Vector2((width / 2) + neck + 0.15f, height - pediment));
        side.Add(new Vector2((width / 2) + neck + 0.15f, height - pediment + 0.16f));
        side.Add(new Vector2(width / 2, height));
        return side;
    }

    // The right half of a bell gable: an ogee curve in to the neck, then a round top.
    private static List<Vector2> BellSide(float width, float height)
    {
        var neck = NeckWidth(GableType.Bell, width) / 2;
        var foot = Math.Min(0.8f, 0.16f * height);
        var waist = 0.62f * height;
        var side = new List<Vector2> { new(width, 0), new(width, foot) };
        for (var i = 1; i <= 10; i++)
        {
            var t = i / 10f;
            var ease = t * t * (3 - (2 * t));
            side.Add(new Vector2(width - (((width / 2) - neck) * ease), foot + ((waist - foot) * t)));
        }

        for (var i = 1; i < 8; i++)
        {
            var angle = i / 8f * Mathf.Pi / 2;
            side.Add(new Vector2((width / 2) + (neck * (float)Math.Cos(angle)), waist + ((height - waist) * (float)Math.Sin(angle))));
        }

        side.Add(new Vector2(width / 2, height));
        return side;
    }

    // The right half of a spout gable: a sloping side up to an upright spout.
    private static List<Vector2> SpoutSide(float width, float height)
    {
        var spout = NeckWidth(GableType.Spout, width) / 2;
        var shoulder = 0.7f * height;
        return
        [
            new(width, 0),
            new((width / 2) + spout, shoulder),
            new((width / 2) + spout + 0.15f, shoulder),
            new((width / 2) + spout + 0.15f, shoulder + 0.15f),
            new((width / 2) + spout, shoulder + 0.15f),
            new((width / 2) + spout, height),
            new(width / 2, height),
        ];
    }

    // A symmetric outline from its right half (eave to apex, apex last): the left half mirrors it.
    private static Vector2[] Mirror(float width, List<Vector2> right)
    {
        var outline = new List<Vector2> { new(0, 0) };
        outline.AddRange(right);
        for (var i = right.Count - 2; i >= 0; i--)
        {
            outline.Add(new Vector2(width - right[i].X, right[i].Y));
        }

        // The mirrored half ends at (0, 0) again; drop the repeat.
        outline.RemoveAt(outline.Count - 1);
        return outline.ToArray();
    }
}
