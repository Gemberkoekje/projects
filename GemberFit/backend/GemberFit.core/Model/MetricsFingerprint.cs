using System.Security.Cryptography;
using System.Text;

namespace GemberFit.core.Model;

/// <summary>
/// A fingerprint of every row (PLAN.md D31): SHA-256 over one line of text per row, so two runs over
/// the same data can be compared with one value. This is how milestone 2 gets checked.
/// </summary>
public static class MetricsFingerprint
{
    /// <summary>The fingerprint of some rows.</summary>
    /// <param name="rows">The rows, in date order.</param>
    /// <returns>64 lower-case hexadecimal digits.</returns>
    public static string Of(IEnumerable<DailyMetrics> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);

        var text = new StringBuilder();
        foreach (var row in rows)
        {
            text.AppendJoin('|', Fields(row)).Append('\n');
        }

        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())));
    }

    private static IEnumerable<string> Fields(DailyMetrics row)
    {
        yield return row.Id;
        yield return row.Complete ? "1" : "0";
        yield return Number(row.Load);
        yield return row.LoadSource.ToString();
        yield return Number(row.Buffer);
        yield return Number(row.Fatigue);
        yield return Number(row.Form);
        yield return Number(row.Readiness);
        yield return Number(row.CoverageHours);
        yield return Number(row.Steps);
        yield return Number(row.StepLockMinutes);
        yield return Number(row.SleepMinutes);
        yield return Number(row.RestingHeartRate);
        yield return Number(row.RestingBaseline);
        yield return Number(row.MaxHeartRate);
        yield return row.MaxHeartRateSource.ToString();
        yield return Number(row.ModelVersion);
    }

    private static string Number(double value) => value.ToString("R", CultureInfo.InvariantCulture);
}
