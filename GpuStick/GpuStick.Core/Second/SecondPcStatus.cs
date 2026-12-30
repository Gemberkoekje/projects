using System.Globalization;
using GpuStick.Core.Line;

namespace GpuStick.Core.Second;

/// <summary>Whether the second PC can be used.</summary>
public enum SecondPcState
{
    /// <summary>Not known yet.</summary>
    None = 0,

    /// <summary>It answers.</summary>
    On = 1,

    /// <summary>It doesn't answer, so it is off, or not in the network.</summary>
    Off = 2,

    /// <summary>Something answers at its address, but we can't get in.</summary>
    NoEntry = 3,
}

/// <summary>How the second PC is at one moment.</summary>
public sealed record SecondPcStatus
{
    private const double Gigabyte = 1024 * 1024 * 1024;

    /// <summary>Not known yet.</summary>
    public static readonly SecondPcStatus Unknown = new() { State = SecondPcState.None };

    /// <summary>It doesn't answer.</summary>
    public static readonly SecondPcStatus Off = new() { State = SecondPcState.Off };

    /// <summary>Whether it can be used.</summary>
    public required SecondPcState State { get; init; }

    /// <summary>Its memory, while it is on.</summary>
    public PcMemory Memory { get; init; } = PcMemory.Unknown;

    /// <summary>Why we can't get in, in the words of ssh, or an empty string.</summary>
    public string Reason { get; init; } = string.Empty;

    /// <summary>It is on.</summary>
    /// <param name="memory">Its memory.</param>
    /// <returns>The status.</returns>
    public static SecondPcStatus On(PcMemory memory) => new() { State = SecondPcState.On, Memory = memory };

    /// <summary>It is there, but we can't get in.</summary>
    /// <param name="words">What ssh wrote. The last line says what went wrong.</param>
    /// <returns>The status.</returns>
    public static SecondPcStatus NoEntry(string words) => new()
    {
        State = SecondPcState.NoEntry,
        Reason = words.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).LastOrDefault(string.Empty).TrimEnd('.'),
    };

    /// <summary>Reads its memory from its answer: all of it and what is free, in bytes.</summary>
    /// <param name="answer">The answer, such as "17010835456 11939852288".</param>
    /// <returns>The memory, or a message when the answer is something else.</returns>
    public static Result<PcMemory> Read(string answer)
    {
        var parts = answer.Split(' ', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 2 && Bytes(parts[0]) is > 0 and var total && Bytes(parts[1]) is >= 0 and var free && free <= total)
        {
            return Result.For(new PcMemory { Total = total / Gigabyte, Free = free / Gigabyte });
        }

        return Result.WithMessages<PcMemory>(ValidationMessage.Error($"The second PC gave an answer that isn't about its memory: {answer}"));
    }

    /// <summary>Says what the switch "I'm using the second PC" means right now.</summary>
    /// <param name="mine">The switch.</param>
    /// <param name="tests">The tests that run there.</param>
    /// <param name="now">The time.</param>
    /// <returns>The text.</returns>
    public string Describe(GpuSwitch mine, IReadOnlyList<Job> tests, DateTimeOffset now) => State switch
    {
        SecondPcState.On when mine.IsOn && tests.Count > 0 => $"On. Yours when {(tests.DistinctBy(j => j.Who).Count() == 1 ? $"{tests[0].Who} is" : "the sessions are")} done, ~{Words.Clock(tests.Max(j => j.StartedAt + j.Estimate))}.",
        SecondPcState.On when mine.IsOn => $"On since {Words.Moment(mine.Since, now)}. No tests there.",
        SecondPcState.On => "Off. Claude can run tests there.",
        SecondPcState.Off => "That PC isn't on. Tests run here.",
        SecondPcState.NoEntry => $"That PC is on, but GPU Stick can't get in{(Reason.Length > 0 ? $": {Reason}" : string.Empty)}. Tests run here.",
        _ => "Looking whether that PC is on.",
    };

    /// <summary>Reads a number of bytes; -1 when it is something else.</summary>
    private static long Bytes(string text) => long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var bytes) ? bytes : -1;
}
