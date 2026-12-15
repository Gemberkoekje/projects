namespace GemberMarket.Core.Game;

/// <summary>The cases of one line planned for a stop.</summary>
internal sealed class StopLoad
{
    public StopLoad(int line, int cases)
    {
        Line = line;
        Cases = cases;
    }

    /// <summary>The line's index among the scenario's lines.</summary>
    public int Line { get; }

    public int Cases { get; set; }
}
