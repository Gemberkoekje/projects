using GemberMarket.Presentation.World.Rules;
using Godot;

namespace GemberMarket.Presentation.World.Traffic;

/// <summary>
/// The decorative traffic's colours as materials/decor.gdshader takes them: arrays of <see cref="Size"/> linear
/// colours, indexed by each instance's custom data. The last shirt and trousers are the delivery driver's livery.
/// </summary>
internal sealed class DecorPalette
{
    /// <summary>The length of every colour array in the shader.</summary>
    public const int Size = 16;

    /// <summary>The index of the driver's shirt and trousers.</summary>
    public const int Crew = Size - 1;

    private readonly Vector3[] paints;
    private readonly Vector3[] frames;
    private readonly Vector3[] shirts;
    private readonly Vector3[] trousers;
    private readonly Vector3[] skins;
    private readonly Vector3[] hairs;

    /// <summary>The palette for the kit's colours and the driver's livery.</summary>
    public DecorPalette(DecorColours colours, DeliveryRules delivery)
    {
        ArgumentNullException.ThrowIfNull(colours);
        ArgumentNullException.ThrowIfNull(delivery);
        PaintCount = colours.Paints.Count;
        FrameCount = colours.Bikes.Count;
        ShirtCount = colours.Shirts.Count;
        TrousersCount = colours.Trousers.Count;
        SkinCount = colours.Skins.Count;
        HairCount = colours.Hairs.Count;
        paints = Fill(colours.Paints);
        frames = Fill(colours.Bikes);
        shirts = Fill(colours.Shirts);
        trousers = Fill(colours.Trousers);
        skins = Fill(colours.Skins);
        hairs = Fill(colours.Hairs);
        shirts[Crew] = Linear(delivery.CrewShirt);
        trousers[Crew] = Linear(delivery.CrewTrousers);
    }

    /// <summary>How many car paints there are.</summary>
    public int PaintCount { get; }

    /// <summary>How many bicycle frame colours there are.</summary>
    public int FrameCount { get; }

    /// <summary>How many shirts there are, not counting the driver's.</summary>
    public int ShirtCount { get; }

    /// <summary>How many trousers there are, not counting the driver's.</summary>
    public int TrousersCount { get; }

    /// <summary>How many skin tones there are.</summary>
    public int SkinCount { get; }

    /// <summary>How many hair colours there are.</summary>
    public int HairCount { get; }

    /// <summary>Sets the shader's colour arrays.</summary>
    public void Apply(ShaderMaterial material)
    {
        ArgumentNullException.ThrowIfNull(material);
        material.SetShaderParameter("paints", paints);
        material.SetShaderParameter("frames", frames);
        material.SetShaderParameter("shirts", shirts);
        material.SetShaderParameter("trousers", trousers);
        material.SetShaderParameter("skins", skins);
        material.SetShaderParameter("hairs", hairs);
    }

    private static Vector3[] Fill(IReadOnlyList<string> colours)
    {
        var result = new Vector3[Size];
        for (var i = 0; i < Size; i++)
        {
            result[i] = i < colours.Count ? Linear(colours[i]) : new Vector3(0.5f, 0.5f, 0.5f);
        }

        return result;
    }

    private static Vector3 Linear(string colour)
    {
        var c = Palette.Parse(colour).SrgbToLinear();
        return new Vector3(c.R, c.G, c.B);
    }
}
