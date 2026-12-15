namespace GemberMarket.Presentation.World.Traffic;

/// <summary>
/// Which part of a person swings, and how, in materials/decor.gdshader: legs and arms about the hip and shoulder
/// while walking, legs about the hip while pedalling. Stored in the vertex's UV.y, so the numbers are fixed; odd
/// numbers are left, even numbers right.
/// </summary>
internal enum DecorLimb
{
    /// <summary>Doesn't move.</summary>
    None = 0,

    /// <summary>Walking: the left leg.</summary>
    LeftLeg = 1,

    /// <summary>Walking: the right leg.</summary>
    RightLeg = 2,

    /// <summary>Walking: the left arm, swinging against the left leg.</summary>
    LeftArm = 3,

    /// <summary>Walking: the right arm.</summary>
    RightArm = 4,

    /// <summary>Cycling: the left leg.</summary>
    LeftPedal = 5,

    /// <summary>Cycling: the right leg.</summary>
    RightPedal = 6,
}
