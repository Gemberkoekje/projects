namespace GpuStick.Core.Line;

/// <summary>Identifies a job.</summary>
/// <param name="Value">The value.</param>
public readonly record struct JobId(Guid Value)
{
    /// <summary>Makes a new id.</summary>
    /// <returns>The id.</returns>
    public static JobId Next() => new(Guid.NewGuid());
}
