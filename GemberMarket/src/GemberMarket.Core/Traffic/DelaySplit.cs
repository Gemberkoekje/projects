using GemberMarket.Core.Causes;

namespace GemberMarket.Core.Traffic;

/// <summary>
/// A delay split by cause: the time a trip or segment took beyond free flow, as shares that add up to the
/// whole delay. A value type with fixed room for <see cref="Capacity"/> shares, so splitting never allocates.
/// </summary>
public struct DelaySplit
{
    /// <summary>The most shares a split holds: rush hour, variation and incidents with their uninformed parts.</summary>
    public const int Capacity = 12;

    private DelayShareBuffer shares;
    private int count;

    /// <summary>How many shares it holds.</summary>
    public readonly int Count => count;

    /// <summary>The whole delay in seconds.</summary>
    public readonly double Total
    {
        get
        {
            var total = 0.0;
            for (var i = 0; i < count; i++)
            {
                total += shares[i].Seconds;
            }

            return total;
        }
    }

    /// <summary>A share by position.</summary>
    /// <param name="index">0 to <see cref="Count"/> − 1.</param>
    /// <returns>The share.</returns>
    public readonly DelayShare this[int index]
    {
        get
        {
            ArgumentOutOfRangeException.ThrowIfNegative(index);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, count);
            return shares[index];
        }
    }

    /// <summary>The seconds put down to a cause, over all incidents.</summary>
    /// <param name="cause">The cause.</param>
    /// <returns>The seconds.</returns>
    public readonly double SecondsOf(CauseKind cause)
    {
        var total = 0.0;
        for (var i = 0; i < count; i++)
        {
            if (shares[i].Cause == cause)
            {
                total += shares[i].Seconds;
            }
        }

        return total;
    }

    /// <summary>Adds seconds to a cause, merging with the share of the same cause and incident.</summary>
    /// <param name="cause">The cause.</param>
    /// <param name="incidentId">The incident, or empty.</param>
    /// <param name="seconds">The seconds.</param>
    public void Add(CauseKind cause, string incidentId, double seconds)
    {
        for (var i = 0; i < count; i++)
        {
            if (shares[i].Cause == cause && string.Equals(shares[i].IncidentId, incidentId, StringComparison.Ordinal))
            {
                shares[i] = shares[i] with { Seconds = shares[i].Seconds + seconds };
                return;
            }
        }

        if (count == Capacity)
        {
            throw new InvalidOperationException($"A delay split holds at most {Capacity} shares.");
        }

        shares[count++] = new DelayShare(cause, incidentId, seconds);
    }

    /// <summary>Adds every share of another split.</summary>
    /// <param name="other">The other split.</param>
    public void Add(in DelaySplit other)
    {
        for (var i = 0; i < other.count; i++)
        {
            var share = other.shares[i];
            Add(share.Cause, share.IncidentId, share.Seconds);
        }
    }

    /// <summary>Puts an incident's shares down to another cause, such as <see cref="CauseKind.DriverUninformed"/>.</summary>
    /// <param name="incidentId">The incident.</param>
    /// <param name="cause">The new cause.</param>
    public void Recause(string incidentId, CauseKind cause)
    {
        var moved = 0.0;
        var keep = 0;
        for (var i = 0; i < count; i++)
        {
            if (string.Equals(shares[i].IncidentId, incidentId, StringComparison.Ordinal) && shares[i].Cause != cause)
            {
                moved += shares[i].Seconds;
            }
            else
            {
                shares[keep++] = shares[i];
            }
        }

        if (keep != count)
        {
            count = keep;
            Add(cause, incidentId, moved);
        }
    }
}
