namespace GpuStick.Core;

/// <summary>One value of a Windows GPU counter.</summary>
/// <param name="Instance">The name Windows gives it, such as "pid_4120_luid_0x0_0xD3B2_phys_0_eng_0_engtype_3D".</param>
/// <param name="Value">The value: a percentage for an engine, bytes for memory.</param>
public readonly record struct CounterSample(string Instance, double Value)
{
    /// <summary>The process the value belongs to, or 0 when the name doesn't say.</summary>
    public int ProcessId
    {
        get
        {
            const string Prefix = "pid_";
            if (!Instance.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase))
            {
                return 0;
            }

            var digits = Instance.AsSpan(Prefix.Length);
            var end = digits.IndexOf('_');
            if (end >= 0)
            {
                digits = digits[..end];
            }

            return int.TryParse(digits, out var id) ? id : 0;
        }
    }

    /// <summary>The part of the name after the process: which engine or memory of which GPU it is about.</summary>
    public string Part
    {
        get
        {
            var luid = Instance.IndexOf("_luid_", StringComparison.OrdinalIgnoreCase);
            return luid < 0 ? string.Empty : Instance[luid..];
        }
    }
}
