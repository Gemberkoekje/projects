using GemberMarket.Core.Content;
using GemberMarket.Core.Game;

namespace GemberMarket.Core.Fleet;

/// <summary>What access rules look at in a vehicle (BUILD_BRIEF §6.2): its size class and power.</summary>
/// <param name="Size">S, M or L.</param>
/// <param name="ZeroEmission">True for electric vehicles: allowed in zero-emission zones.</param>
/// <param name="Quiet">True for quiet-certified vehicles: allowed in quiet hours.</param>
public readonly record struct VehicleClass(SizeClass Size, bool ZeroEmission, bool Quiet)
{
    /// <summary>The class of a vehicle type: electric vehicles are zero-emission and quiet.</summary>
    /// <param name="type">The vehicle type.</param>
    /// <returns>Its class.</returns>
    public static VehicleClass Of(VehicleTypeEntry type)
    {
        ArgumentNullException.ThrowIfNull(type);
        var electric = type.Power == PowerType.Electric;
        return new VehicleClass(type.Size, electric, electric);
    }

    /// <summary>Whether this vehicle may enter a road with these rules at this time of day.</summary>
    /// <param name="access">The road's access rules.</param>
    /// <param name="timeOfDay">Seconds since midnight when it enters.</param>
    /// <returns>True when it may.</returns>
    public bool MayEnter(SegmentAccess access, int timeOfDay)
    {
        ArgumentNullException.ThrowIfNull(access);
        if (Size > access.MaxSize || (access.ZeroEmissionOnly && !ZeroEmission))
        {
            return false;
        }

        // Plain loops: routing calls this for every arc it relaxes and must not allocate.
        if (access.Hours.Count > 0 && !InAny(access.Hours, timeOfDay))
        {
            return false;
        }

        return Quiet || !InAny(access.QuietHours, timeOfDay);
    }

    private static bool InAny(IReadOnlyList<TimeWindow> windows, int timeOfDay)
    {
        for (var i = 0; i < windows.Count; i++)
        {
            if (windows[i].Contains(timeOfDay))
            {
                return true;
            }
        }

        return false;
    }
}
