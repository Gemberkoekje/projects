using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json;

namespace GpuStick.Cli;

/// <summary>
/// "gpu there": the part of gpu that runs on the second PC, for gpu on this one. It gets the files and starts the test, and
/// passes the output on. The test itself runs in a process of its own (<see cref="ThereHost" />), so it doesn't notice when the
/// connection is gone. gpu then connects again, and goes on where it was.
/// </summary>
internal static class ThereCommand
{
    /// <summary>How often to say something at least.</summary>
    private static readonly TimeSpan Beat = TimeSpan.FromSeconds(2);

    /// <summary>How often to look for new output.</summary>
    private static readonly TimeSpan Pace = TimeSpan.FromMilliseconds(200);

    /// <summary>How long gpu on the other side may be silent. After that, nobody listens any more.</summary>
    private static readonly TimeSpan Silence = TimeSpan.FromSeconds(30);

    private static readonly TimeSpan StartTime = TimeSpan.FromSeconds(30);

    private const int MostAtOnce = 128 * 1024;

    /// <summary>Runs it.</summary>
    /// <param name="args">The arguments after "there".</param>
    /// <returns>The exit code. gpu on the other side doesn't look at it.</returns>
    public static async Task<int> Run(string[] args)
    {
        if (args is ["host", var hosted] && Guid.TryParse(hosted, out var id))
        {
            return ThereHost.Run(new JobId(id));
        }

        await using var input = Console.OpenStandardInput();
        await using var output = Console.OpenStandardOutput();
        var wire = new Wire(input, output);
        try
        {
            switch (args)
            {
                case ["start"]:
                    await Start(wire);
                    return ExitCodes.Ok;

                case ["follow", var followed, var seen, var seenErrors] when Guid.TryParse(followed, out var job) && long.TryParse(seen, out var outputFrom) && long.TryParse(seenErrors, out var errorsFrom):
                    await Follow(wire, new ThereJob(ThereFolders.Job(new JobId(job))), outputFrom, errorsFrom);
                    return ExitCodes.Ok;

                default:
                    return ExitCodes.Usage;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or Win32Exception or JsonException)
        {
            // Not worth a crash here: the test then runs on the other PC. If the connection is what went wrong, nobody hears this.
            await Tell(wire, ex.Message);
            return 1;
        }
    }

    private static async Task Tell(Wire wire, string problem)
    {
        try
        {
            await wire.Send(new ThereNews { Problem = problem }, CancellationToken.None);
        }
        catch (IOException)
        {
            // Nobody listens any more.
        }
    }

    private static async Task Start(Wire wire)
    {
        var said = await wire.Read<ThereHello>(CancellationToken.None);
        if (!said.IsValid)
        {
            return;
        }

        var hello = said.Value;
        var java = hello.Java > 0 ? ThereFolders.Java(hello.Java) : string.Empty;
        if (hello.Java > 0 && java.Length == 0)
        {
            await wire.Send(new ThereWelcome { Problem = $"It has no Java {hello.Java.ToString(CultureInfo.InvariantCulture)}." }, CancellationToken.None);
            return;
        }

        var (folder, hold) = ThereFolders.Claim(hello.Project);
        ThereJob job;
        await using (hold)
        {
            var copies = hello.Bundles.Select((_, i) => new Copy(i == 0 ? folder : Path.Combine(folder + ".with", i.ToString(CultureInfo.InvariantCulture)))).ToArray();
            var files = copies.SelectMany((_, i) => hello.Bundles[i].Files, (c, f) => (Copy: c, File: f)).ToArray();
            var first = 0;
            var needed = new List<int>();
            foreach (var (copy, bundle) in copies.Zip(hello.Bundles))
            {
                needed.AddRange(copy.Prepare(bundle.Files).Select(n => n + first));
                first += bundle.Files.Count;
            }

            await wire.Send(new ThereWelcome { Places = [.. copies.Zip(hello.Bundles, (c, b) => Path.Combine(c.Folder, b.Name))], Needed = needed, JavaHome = java }, CancellationToken.None);
            var start = await wire.Read<ThereStart>(CancellationToken.None);
            if (!start.IsValid)
            {
                return;
            }

            await Receive(wire, needed.ConvertAll(n => files[n]));
            foreach (var (copy, bundle) in copies.Zip(hello.Bundles))
            {
                copy.Complete(bundle.Files);
            }

            job = new ThereJob(ThereFolders.Job(hello.Job));
            job.Make(new ThereTask { Command = start.Value.Command, Variables = start.Value.Variables, Folder = folder, IsMerged = start.Value.IsMerged });
            Detached.Start($"there host {hello.Job.Value:N}");
            await Started(wire, job);
        }

        await Follow(wire, job, 0, 0);
    }

    private static async Task Receive(Wire wire, List<(Copy Copy, SentFile File)> files)
    {
        var said = Stopwatch.GetTimestamp();
        foreach (var (copy, file) in files)
        {
            var size = long.Parse(await wire.ReadLine(CancellationToken.None) is { Length: > 0 } line ? line : throw new EndOfStreamException("The connection ended during the copying."), CultureInfo.InvariantCulture);
            if (size < 0)
            {
                // It was removed on the other side in the meantime.
                continue;
            }

            await using (var target = copy.Create(file))
            {
                await wire.ReadTo(target, size, Progress, CancellationToken.None);
            }

            copy.Finish(file);
        }

        async Task Progress()
        {
            if (Stopwatch.GetElapsedTime(said) >= Beat)
            {
                said = Stopwatch.GetTimestamp();
                await wire.Send(new ThereNews(), CancellationToken.None);
            }
        }
    }

    /// <summary>Waits until the test has started, so nobody else takes its copy of the project before that.</summary>
    private static async Task Started(Wire wire, ThereJob job)
    {
        var since = Stopwatch.GetTimestamp();
        while (!job.IsRunning && !job.IsDone)
        {
            if (Stopwatch.GetElapsedTime(since) > StartTime)
            {
                throw new IOException("It didn't start there.");
            }

            await Task.Delay(Pace);
        }

        await wire.Send(new ThereNews(), CancellationToken.None);
    }

    /// <summary>Passes the output on until the test is done, or nobody listens any more.</summary>
    private static async Task Follow(Wire wire, ThereJob job, long outputFrom, long errorsFrom)
    {
        using var ended = new CancellationTokenSource();
        var listening = Listen(wire, job, ended);
        var said = 0L;
        while (!ended.IsCancellationRequested)
        {
            // Look at this before the output: what comes after it, belongs to the test.
            var isRunning = job.IsRunning;
            var isDone = job.IsDone;
            var news = new ThereNews { Output = await Read(job.Output, outputFrom), Errors = await Read(job.Errors, errorsFrom), Memory = job.Memory };
            outputFrom += news.Output.Length;
            errorsFrom += news.Errors.Length;
            var isSilent = news.Output.Length + news.Errors.Length == 0;
            if (isSilent && isDone)
            {
                var result = job.Result();
                await wire.Send(news with { IsDone = result.Problem.Length == 0, ExitCode = result.ExitCode, MostMemory = result.MostMemory, Problem = result.Problem }, CancellationToken.None);

                // It answers when it has everything.
                await listening;
                return;
            }

            if (isSilent && !isRunning)
            {
                await wire.Send(new ThereNews { Problem = "The test isn't there any more." }, CancellationToken.None);
                return;
            }

            if (!isSilent || said == 0 || Stopwatch.GetElapsedTime(said) >= Beat)
            {
                said = Stopwatch.GetTimestamp();
                await wire.Send(news, CancellationToken.None);
            }

            if (isSilent)
            {
                await Task.Delay(Pace);
            }
        }
    }

    /// <summary>Takes note of each time that the other side shows that it is still there, until it isn't.</summary>
    private static async Task Listen(Wire wire, ThereJob job, CancellationTokenSource ended)
    {
        try
        {
            while (true)
            {
                switch (await wire.ReadLine(CancellationToken.None).WaitAsync(Silence, CancellationToken.None))
                {
                    case "":
                        return;

                    case ThereWords.Stop:
                        job.Stop();
                        return;

                    case ThereWords.GotAll:
                        job.Forget();
                        return;

                    default:
                        job.Ask();
                        break;
                }
            }
        }
        catch (Exception ex) when (ex is IOException or TimeoutException)
        {
            // The connection is gone. The test goes on for a while: see ThereHost.
        }
        finally
        {
            await ended.CancelAsync();
        }
    }

    private static async Task<ReadOnlyMemory<byte>> Read(string path, long from)
    {
        if (!File.Exists(path))
        {
            return default;
        }

        await using var log = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        var part = new byte[Math.Clamp(log.Length - from, 0, MostAtOnce)];
        log.Position = from;
        return part.AsMemory(0, await log.ReadAtLeastAsync(part, part.Length, throwOnEndOfStream: false));
    }
}
