namespace GemberMarket.Core.Traffic;

/// <summary>A piecewise-linear function through sorted points, flat outside them: rush-hour curves and the variation's quantile function.</summary>
internal sealed class PiecewiseLinear
{
    private readonly double[] xs;
    private readonly double[] ys;

    public PiecewiseLinear(IReadOnlyList<(double X, double Y)> points)
    {
        xs = points.Select(p => p.X).ToArray();
        ys = points.Select(p => p.Y).ToArray();
    }

    public double Lowest => ys.Min();

    public double At(double x)
    {
        if (x <= xs[0])
        {
            return ys[0];
        }

        for (var i = 1; i < xs.Length; i++)
        {
            if (x <= xs[i])
            {
                var t = (x - xs[i - 1]) / (xs[i] - xs[i - 1]);
                return ys[i - 1] + ((ys[i] - ys[i - 1]) * t);
            }
        }

        return ys[^1];
    }
}
