namespace GemberFit.core.Model;

/// <summary>Banister's TRIMP per minute, with the load floor (PLAN.md D25).</summary>
public static class Trimp
{
    /// <summary>The training impulse of one minute.</summary>
    /// <param name="bpm">The minute's heart rate.</param>
    /// <param name="rest">The resting heart rate.</param>
    /// <param name="max">The maximum heart rate.</param>
    /// <param name="settings">The coefficients and the floor.</param>
    /// <returns><c>r · a · e^(b · r)</c> for the heart-rate reserve fraction r, or 0 below the floor.</returns>
    public static double PerMinute(double bpm, double rest, double max, ModelSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        if (max <= rest)
        {
            return 0;
        }

        var reserve = Math.Clamp((bpm - rest) / (max - rest), 0, 1);
        return reserve < settings.LoadFloor
            ? 0
            : reserve * settings.TrimpFactor * Math.Exp(settings.TrimpExponent * reserve);
    }
}
