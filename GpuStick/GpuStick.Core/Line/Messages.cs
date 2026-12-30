using System.Text.Json;

namespace GpuStick.Core.Line;

/// <summary>What a <see cref="ClientMessage" /> is about.</summary>
public enum ClientMessageKind
{
    /// <summary>Not set.</summary>
    None = 0,

    /// <summary>Asks how things are. The app answers and hangs up.</summary>
    Status = 1,

    /// <summary>Asks for the GPU or for memory, or tells about a job that already runs.</summary>
    Run = 2,

    /// <summary>Tells which processes belong to the running job.</summary>
    Processes = 3,

    /// <summary>Tells that the job is done.</summary>
    Done = 4,

    /// <summary>Waits for a warning that a job of a session takes much longer than expected.</summary>
    Watch = 5,

    /// <summary>Tells that the job can't run on the second PC after all, and asks for a place in line to run it here.</summary>
    Back = 6,
}

/// <summary>
/// What the gpu command says to the app: one line of JSON over a named pipe. The connection is the job's hold on
/// the GPU: when it breaks, the app takes the job out of the line.
/// </summary>
public sealed record ClientMessage
{
    /// <summary>What it is about.</summary>
    public required ClientMessageKind Kind { get; init; }

    /// <summary>The job, for <see cref="ClientMessageKind.Run" /> and <see cref="ClientMessageKind.Back" />.</summary>
    public Job Job { get; init; }

    /// <summary>The session, for <see cref="ClientMessageKind.Watch" />.</summary>
    public SessionId Session { get; init; }

    /// <summary>The process ids, for <see cref="ClientMessageKind.Processes" />.</summary>
    public IReadOnlyList<int> Processes { get; init; } = [];

    /// <summary>What the job uses on the second PC now, in GB, for <see cref="ClientMessageKind.Processes" />.</summary>
    public double MemoryThere { get; init; }

    /// <summary>Why, for <see cref="ClientMessageKind.Back" />.</summary>
    public string Reason { get; init; } = string.Empty;

    /// <summary>The exit code of the command, for <see cref="ClientMessageKind.Done" />.</summary>
    public int ExitCode { get; init; }

    /// <summary>The most memory the command used, in GB, for <see cref="ClientMessageKind.Done" />. 0 when that isn't known.</summary>
    public double MostMemory { get; init; }

    /// <summary>Writes the message as one line.</summary>
    /// <returns>The JSON.</returns>
    public string ToLine() => JsonSerializer.Serialize(this);

    /// <summary>Reads a message.</summary>
    /// <param name="line">The JSON.</param>
    /// <returns>The message, or one of kind <see cref="ClientMessageKind.None" /> when it makes no sense.</returns>
    public static ClientMessage FromLine(string line) => MessageLine.Read(line, new ClientMessage { Kind = ClientMessageKind.None });
}

/// <summary>What the app says to the gpu command: one line of JSON.</summary>
public sealed record ServerMessage
{
    /// <summary>The verdict on the job, or <see cref="Verdict.None" /> for an answer to anything else.</summary>
    public required Verdict Verdict { get; init; }

    /// <summary>What to tell the session. Empty when there is nothing (more) to watch.</summary>
    public required string Text { get; init; }

    /// <summary>How long the job is expected to take, for <see cref="Verdict.GoThere" />: it takes longer there.</summary>
    public TimeSpan Estimate { get; init; }

    /// <summary>Writes the message as one line.</summary>
    /// <returns>The JSON.</returns>
    public string ToLine() => JsonSerializer.Serialize(this);

    /// <summary>Reads a message.</summary>
    /// <param name="line">The JSON.</param>
    /// <returns>The message, or an empty one when it makes no sense.</returns>
    public static ServerMessage FromLine(string line) => MessageLine.Read(line, new ServerMessage { Verdict = Verdict.None, Text = string.Empty });
}

/// <summary>Reads a line of JSON.</summary>
internal static class MessageLine
{
    public static T Read<T>(string line, T otherwise)
    {
        try
        {
            return JsonSerializer.Deserialize<T>(line) ?? otherwise;
        }
        catch (JsonException)
        {
            return otherwise;
        }
    }
}
