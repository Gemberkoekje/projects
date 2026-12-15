namespace GemberMarket.Core.Visual;

/// <summary>
/// Something that fills a <see cref="FrameBuffer"/>: the simulation, or a <see cref="ScriptedFeed"/>
/// for Track W. Times are fractional so the world moves smoothly between whole game seconds.
/// </summary>
public interface IFrameSource
{
    /// <summary>A buffer sized for this source's vehicles and map.</summary>
    /// <returns>A new buffer.</returns>
    FrameBuffer CreateBuffer();

    /// <summary>Fills the buffer for a moment in game time. Doesn't allocate.</summary>
    /// <param name="buffer">A buffer from <see cref="CreateBuffer"/>.</param>
    /// <param name="time">Game seconds since the scenario's first midnight.</param>
    void Fill(FrameBuffer buffer, double time);
}
