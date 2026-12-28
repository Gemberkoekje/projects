namespace GpuStick.Cli;

/// <summary>
/// "gpu watch": waits until a job of this session takes much longer than expected, says so and ends with exit code
/// <see cref="ExitCodes.Late" />. As a hook of Claude Code with "asyncRewake", that wakes the session. It ends quietly
/// when there is nothing to watch, so it never wakes a session for nothing.
/// </summary>
internal static class WatchCommand
{
    /// <summary>
    /// The session this process belongs to, if any. Claude Code sets it for the commands and the hooks of
    /// a session, so scripts a session starts have it too.
    /// </summary>
    public static SessionId Session { get; } = new(Environment.GetEnvironmentVariable("CLAUDE_CODE_SESSION_ID") ?? string.Empty);

    /// <summary>Waits.</summary>
    /// <returns>One of <see cref="ExitCodes" />.</returns>
    public static async Task<int> Run()
    {
        if (!Session.IsKnown)
        {
            await Console.Error.WriteLineAsync("gpu: gpu watch is for a hook of Claude Code: CLAUDE_CODE_SESSION_ID isn't set.");
            return ExitCodes.Usage;
        }

        ParentWatch.Start(() => Environment.Exit(ExitCodes.Ok));

        using var connection = new Connection();
        if (!await connection.Open(new ClientMessage { Kind = ClientMessageKind.Watch, Session = Session }, TimeSpan.Zero))
        {
            return ExitCodes.Ok;
        }

        var answers = await connection.Receive();
        if (answers.Count == 0 || answers[0].Text.Length == 0)
        {
            return ExitCodes.Ok;
        }

        await Console.Error.WriteLineAsync(answers[0].Text);
        return ExitCodes.Late;
    }
}
