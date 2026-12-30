namespace GpuStick.Core;

/// <summary>The "I'm using my GPU" switch, or the one of the second PC: its position, and since when it has been there.</summary>
public sealed record GpuSwitch
{
    /// <summary>True when the user has claimed the GPU, or the second PC.</summary>
    public required bool IsOn { get; init; }

    /// <summary>When the switch was last moved.</summary>
    public required DateTimeOffset Since { get; init; }

    /// <summary>Puts the switch in a position. Putting it where it already is keeps <see cref="Since" />.</summary>
    /// <param name="on">The wanted position.</param>
    /// <param name="at">The time of the change.</param>
    /// <returns>The switch in the wanted position.</returns>
    public GpuSwitch Turn(bool on, DateTimeOffset at) => on == IsOn ? this : new GpuSwitch { IsOn = on, Since = at };
}
