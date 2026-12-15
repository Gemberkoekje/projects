namespace GemberMarket.Presentation.World.Rules;

/// <summary>The outline of a front gable on a <see cref="RoofType.FrontGable"/> roof.</summary>
internal enum GableType
{
    None = 0,

    /// <summary>A plain triangle (puntgevel).</summary>
    Straight,

    /// <summary>Stepped sides with stone caps (trapgevel).</summary>
    Step,

    /// <summary>A tall narrow neck between curved shoulders (halsgevel).</summary>
    Neck,

    /// <summary>A bell-shaped outline with a round top (klokgevel).</summary>
    Bell,

    /// <summary>A triangle ending in a short upright spout (tuitgevel).</summary>
    Spout,

    /// <summary>A straight top with a projecting cornice, the roof behind it (lijstgevel).</summary>
    Cornice,
}
