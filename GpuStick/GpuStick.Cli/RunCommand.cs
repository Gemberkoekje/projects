using System.Diagnostics;

namespace GpuStick.Cli;

/// <summary>"gpu run": waits for the GPU or for memory, runs the command, and gives them back.</summary>
/// <param name="request">What to run, and for whom.</param>
/// <param name="clock">Gives the time.</param>
internal sealed class RunCommand(RunRequest request, TimeProvider clock)
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(3);

    /// <summary>When to look at the processes of a job for the first time: a short job is over before <see cref="Pace" />.</summary>
    private static readonly TimeSpan FirstLook = TimeSpan.FromMilliseconds(500);

    /// <summary>How often a running job tells the app about its processes, or looks whether a stopped app is back.</summary>
    private static readonly TimeSpan Pace = TimeSpan.FromSeconds(2);

    /// <summary>How long a waiting command waits for the app to come back, for instance during an update.</summary>
    private static readonly TimeSpan LongestGap = TimeSpan.FromMinutes(2);

    /// <summary>From how much memory a job that didn't ask for any hears what it used, in GB.</summary>
    private const double Much = 2;

    private readonly Strays strays = new();
    private readonly Luggage luggage = new(request);
    private volatile Func<Task> stopThere = NotThere;

    private Job job = new()
    {
        Id = JobId.Next(),
        Who = request.Who,
        Session = WatchCommand.Session,
        Why = request.Why,
        Estimate = request.Estimate,
        Share = request.Share,
        Memory = request.Memory,
        IsMemoryExclusive = request.IsMemoryExclusive,
        MayGoThere = request.IsAnywhere,
        Mode = request.Mode,
        Command = string.Join(' ', request.Command),
        Folder = Environment.CurrentDirectory,
        AskedAt = clock.GetLocalNow(),
    };

    /// <summary>Runs it.</summary>
    /// <returns>The exit code of the command, or one of <see cref="ExitCodes" />.</returns>
    public async Task<int> Run()
    {
        if (request.IsAnywhere && luggage.Problems() is { Count: > 0 } problems)
        {
            Say(string.Join($"{Environment.NewLine}gpu: ", problems));
            return ExitCodes.Usage;
        }

        ParentWatch.Start(Stop);

        using var connection = new Connection();
        if (!await connection.Open(Hello(), Patience))
        {
            Say("Not started. GPU Stick, the app that keeps track of the GPU, isn't running.");
            Say("Ask the user to start it, or when you may proceed without it.");
            return ExitCodes.AskUser;
        }

        while (true)
        {
            var answers = await connection.Receive();
            if (answers.Count == 0)
            {
                if (await connection.Open(Hello(), LongestGap))
                {
                    continue;
                }

                Say("Not started. GPU Stick has stopped. Ask the user to start it, or when you may proceed without it.");
                return ExitCodes.AskUser;
            }

            switch (answers[0].Verdict)
            {
                case Verdict.Go:
                    Say(answers[0].Text);
                    return await RunJob(connection);

                case Verdict.GoThere:
                    var end = await RunThere(connection, answers[0].Estimate);
                    if (end.IsDone)
                    {
                        return end.ExitCode;
                    }

                    await ComeBack(connection, end.Problem);
                    break;

                case Verdict.Ask:
                    SayAsk(answers[0].Text);
                    return ExitCodes.AskUser;

                case Verdict.Replaced:
                    Say(answers[0].Text);
                    return ExitCodes.Ok;

                default:
                    Say(answers[0].Text);
                    break;
            }
        }
    }

    private static void SayAsk(string reason)
    {
        Say($"Not started. {reason}");
        Say("Ask the user in the chat when you may proceed. Meanwhile, stay in line: run the same command with --wait, in the background.");
        Say("It then starts by itself when there is room, or when the user clicks \"Let it run now\" in GPU Stick.");
        Say("If the user says yes in the chat, run it with --user-ok instead. That replaces the one that waits.");
    }

    /// <summary>Runs the test on the second PC.</summary>
    /// <param name="connection">The connection with the app.</param>
    /// <param name="estimate">How long it should take there.</param>
    /// <returns>How it ended. When it isn't done, it has to run here.</returns>
    private async Task<ThereNews> RunThere(Connection connection, TimeSpan estimate)
    {
        job = job with { StartedAt = clock.GetLocalNow(), IsThere = true, Estimate = estimate };
        Say("Started on the second PC. Files that it writes stay there.");
        using var run = new SecondPcRun(luggage, job.Id, Say, StillThere);
        Console.CancelKeyPress += StopWithKeys;
        stopThere = run.Stop;
        var end = await run.Run();
        stopThere = NotThere;
        Console.CancelKeyPress -= StopWithKeys;
        if (end.IsDone)
        {
            await End(connection, end.ExitCode, end.MostMemory);
            Say($"Done. It used at most {Words.Memory(end.MostMemory)} of memory on the second PC, and asked for {Words.Memory(job.Memory)}.");
        }

        return end;

        async Task StillThere(double memory)
        {
            if (!await connection.Send(new ClientMessage { Kind = ClientMessageKind.Processes, MemoryThere = memory }))
            {
                // The app has stopped. The test goes on; tell the app about it when it is back.
                await connection.Open(Hello(), TimeSpan.Zero);
            }
        }
    }

    /// <summary>
    /// Goes back in line, to run here. It keeps the place it had. If the user has the PC by now it waits for them: the session
    /// thinks that its test runs, so telling it to ask makes no sense any more.
    /// </summary>
    private async Task ComeBack(Connection connection, string problem)
    {
        Say($"It can't run on the second PC. {problem} It runs on this PC instead.");
        job = job with { StartedAt = DateTimeOffset.MinValue, IsThere = false, MayGoThere = false, Estimate = request.Estimate, Mode = job.Mode == RunMode.Ask ? RunMode.Wait : job.Mode };
        if (!await connection.Send(new ClientMessage { Kind = ClientMessageKind.Back, Job = job, Reason = problem }))
        {
            await connection.Open(Hello(), LongestGap);
        }
    }

    private async Task<int> RunJob(Connection connection)
    {
        job = job with { StartedAt = clock.GetLocalNow() };
        if (!JobObject.Enter())
        {
            Say("Warning: if this session is stopped, the command may keep running.");
        }

        // Ctrl+C also reaches the command. Wait for it to end, so the GPU isn't given away too early.
        Console.CancelKeyPress += (_, e) => e.Cancel = true;

        using var process = new Process();
        if (!Launcher.Start(process, request.Command, hasInput: true))
        {
            Say($"Can't start {request.Command[0]}: there is no such program.");
            await End(connection, ExitCodes.NotFound, 0);
            return ExitCodes.NotFound;
        }

        var ended = process.WaitForExitAsync();
        for (var pause = FirstLook; await Task.WhenAny(ended, Task.Delay(pause)) != ended; pause = Pace)
        {
            var inJob = JobObject.Processes();
            if (!await connection.Send(new ClientMessage { Kind = ClientMessageKind.Processes, Processes = [.. inJob, .. strays.Look(inJob, job.StartedAt)] }))
            {
                // The app has stopped. The job goes on; tell the app about it when it is back.
                await connection.Open(Hello(), TimeSpan.Zero);
            }
        }

        var most = JobObject.MostMemory() + strays.MostMemory;
        JobObject.Release();
        await End(connection, process.ExitCode, most);
        if (job.Memory > 0)
        {
            Say($"Done. It used at most {Words.Memory(most)} of memory, and asked for {Words.Memory(job.Memory)}.");
        }
        else if (job.NeedsMemory || most >= Much)
        {
            Say($"Done. It used at most {Words.Memory(most)} of memory.");
        }

        return process.ExitCode;
    }

    private static Task End(Connection connection, int exitCode, double memory) => connection.Send(new ClientMessage { Kind = ClientMessageKind.Done, ExitCode = exitCode, MostMemory = memory });

    private ClientMessage Hello() => new() { Kind = ClientMessageKind.Run, Job = job };

    private static Task NotThere() => Task.CompletedTask;

    private void StopWithKeys(object sender, ConsoleCancelEventArgs e)
    {
        // Not yet: the test there has to hear it first.
        e.Cancel = true;
        _ = Stop("Ctrl+C.");
    }

    private void Stop() => _ = Stop("The shell that started this has ended.");

    private async Task Stop(string reason)
    {
        Say($"Stopped: {reason}");
        await stopThere();
        strays.End(JobObject.Processes());
        Environment.Exit(1);
    }

    /// <summary>Our own words go to the error output, so they don't end up in the output of the command.</summary>
    private static void Say(string text) => Console.Error.WriteLine($"gpu: {text}");
}
