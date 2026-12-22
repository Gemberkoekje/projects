namespace GemberMarket.Presentation.World.Countryside;

/// <summary>
/// Everything of the country that moves by itself: trains, ships, the sails of the mills, the wind turbines and the
/// barriers of the level crossings. Where each is follows from the time alone, so a film shows the same every run.
/// </summary>
internal sealed class MovingScenery
{
    private readonly List<Action<double>> moves = [];

    /// <summary>The barriers of the level crossings, which the traffic stops for.</summary>
    public List<Barrier> Barriers { get; } = [];

    /// <summary>Adds something that moves: called with the country's time in seconds.</summary>
    public void Add(Action<double> move)
    {
        ArgumentNullException.ThrowIfNull(move);
        moves.Add(move);
    }

    /// <summary>Adds a barrier.</summary>
    public void Add(Barrier barrier)
    {
        ArgumentNullException.ThrowIfNull(barrier);
        Barriers.Add(barrier);
    }

    /// <summary>Puts everything where it is at a time.</summary>
    /// <param name="time">The country's time, in seconds; 0 is when the van's film starts.</param>
    public void Show(double time)
    {
        foreach (var move in moves)
        {
            move(time);
        }
    }
}
