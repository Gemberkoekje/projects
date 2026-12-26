namespace GpuStick.Core;

/// <summary>"Did you forget the switch?": which program uses the GPU heavily while the switch is off.</summary>
public sealed record Reminder
{
    /// <summary>The average usage, in percent, that counts as heavy.</summary>
    public const double Heavy = 50;

    /// <summary>
    /// The average below which a reminder goes away. Lower than <see cref="Heavy" />, so a program that goes
    /// up and down around that doesn't bring the same reminder again and again.
    /// </summary>
    public const double Quiet = 25;

    /// <summary>Nothing to ask.</summary>
    public static readonly Reminder None = new() { Program = string.Empty, Since = DateTimeOffset.MinValue };

    /// <summary>The program, or an empty string when there is nothing to ask.</summary>
    public required string Program { get; init; }

    /// <summary>Since when it uses the GPU heavily.</summary>
    public required DateTimeOffset Since { get; init; }

    /// <summary>Whether there is something to ask.</summary>
    public bool IsNeeded => Program.Length > 0;

    /// <summary>Decides what to ask now. A reminder stays with its program until that one calms down.</summary>
    /// <param name="averages">The average usage per program, busiest first.</param>
    /// <param name="notMe">The programs the user answered "Not me" for.</param>
    /// <param name="from">The start of the time the averages are about.</param>
    /// <returns>This reminder, another one, or <see cref="None" />.</returns>
    public Reminder Next(IReadOnlyCollection<ProgramUsage> averages, IReadOnlyCollection<string> notMe, DateTimeOffset from)
    {
        var candidates = averages.Where(p => !notMe.Contains(p.Name)).ToArray();
        if (Array.Exists(candidates, p => p.Name == Program && p.UsagePercent >= Quiet))
        {
            return this;
        }

        return candidates
            .Where(p => p.UsagePercent >= Heavy)
            .Select(p => new Reminder { Program = p.Name, Since = from })
            .FirstOrDefault(None);
    }
}
