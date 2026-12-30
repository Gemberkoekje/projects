using System.ComponentModel;
using System.Diagnostics;
using System.Security.Cryptography;

namespace GpuStick.Cli;

/// <summary>
/// Runs a test on the second PC. It copies what is new, starts the test there, and passes its output on. When the connection is
/// gone it connects again and goes on where it was.
/// </summary>
/// <param name="luggage">What goes along.</param>
/// <param name="job">The job.</param>
/// <param name="say">Tells the session something.</param>
/// <param name="alive">Called every few seconds while it goes well, with the memory that the test uses in GB.</param>
internal sealed class SecondPcRun(Luggage luggage, JobId job, Action<string> say, Func<double, Task> alive) : IDisposable
{
    /// <summary>How much may go over before a test. More takes several minutes over Wi-Fi, and then it can better run here.</summary>
    private const long MostToCopy = 500L * 1024 * 1024;

    /// <summary>How long that PC may be silent before we connect again. It says something every two seconds.</summary>
    private static readonly TimeSpan Silence = TimeSpan.FromSeconds(15);

    /// <summary>How long the first answer may take. That PC may just have been turned on.</summary>
    private static readonly TimeSpan FirstAnswer = TimeSpan.FromSeconds(45);

    /// <summary>How long to try to connect again before the test starts again on this PC.</summary>
    private static readonly TimeSpan GiveUp = TimeSpan.FromMinutes(3);

    private static readonly TimeSpan Retry = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan Beat = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan CopyTime = TimeSpan.FromMinutes(3);
    private static readonly TimeSpan LongestStop = TimeSpan.FromSeconds(4);

    /// <summary>No news: the connection is gone, and we don't know how the test is.</summary>
    private static readonly ThereNews Lost = new();

    private readonly Stream output = Console.OpenStandardOutput();
    private readonly Stream errors = Console.OpenStandardError();
    private readonly SecondPcStore store = new(AppFolder.SecondPc);

    private SecondPc pc = new() { Address = string.Empty, Account = string.Empty, Key = string.Empty };
    private string gpu = string.Empty;
    private volatile Func<Task> tellToStop = () => Task.CompletedTask;
    private long outputSeen;
    private long errorsSeen;
    private long answeredAt = Stopwatch.GetTimestamp();
    private long toldAt = Stopwatch.GetTimestamp();
    private bool isGap;
    private volatile bool isStopping;

    /// <summary>Runs it.</summary>
    /// <returns>How it ended: it is done, or it has a problem and should run on this PC.</returns>
    public async Task<ThereNews> Run()
    {
        try
        {
            var found = store.Load();
            var hello = luggage.Pack(job);
            if (!found.IsValid || !hello.IsValid)
            {
                return Problem(string.Join(' ', found.Messages.Concat(hello.Messages).Select(m => m.Message)));
            }

            pc = found.Value;
            gpu = await Version();
            var news = await Begin(hello.Value);
            while (!news.IsDone && news.Problem.Length == 0)
            {
                if (isStopping)
                {
                    // Whoever stops us ends this process.
                    await Task.Delay(Timeout.Infinite);
                }

                if (Stopwatch.GetElapsedTime(answeredAt) > GiveUp)
                {
                    return Problem("It has stopped answering.");
                }

                if (!isGap)
                {
                    isGap = true;
                    say("No connection with the second PC. The test goes on there; trying to connect again.");
                }

                await Task.Delay(Retry);
                news = await Resume();
            }

            return news;
        }
        catch (Exception ex) when (ex is Win32Exception or IOException or UnauthorizedAccessException)
        {
            return Problem(ex.Message);
        }
    }

    /// <summary>Stops the test there. If it can't be reached now, it stops by itself in a few minutes.</summary>
    /// <returns>A task that ends when it knows, or after a few seconds.</returns>
    public async Task Stop()
    {
        isStopping = true;
        await Task.WhenAny(tellToStop(), Task.Delay(LongestStop));
    }

    /// <inheritdoc />
    public void Dispose()
    {
        output.Dispose();
        errors.Dispose();
    }

    private static async Task Stop(SshLink link)
    {
        try
        {
            await link.Send(w => w.WriteLine(ThereWords.Stop, CancellationToken.None));

            // It hangs up when it knows.
            _ = await link.End(LongestStop);
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException)
        {
            // There is no connection now.
        }
    }

    private static ThereNews Problem(string text) => new() { Problem = text };

    /// <summary>
    /// Finds the gpu for the second PC. It is another build than this one, because that PC may have no .NET. It goes in a folder
    /// with its version, so that a new one never gets in the way of a test that still runs.
    /// </summary>
    private static async Task<string> Version()
    {
        await using var file = File.OpenRead(File.Exists(ForThere) ? ForThere : throw new FileNotFoundException($"{ForThere} is missing. Install GPU Stick again."));
        return Convert.ToHexString(await SHA256.HashDataAsync(file))[..12];
    }

    private static string ForThere => Path.Combine(AppContext.BaseDirectory, "there", "gpu.exe");

    /// <summary>The command that runs gpu there, or says that it isn't there.</summary>
    private string Gpu(string arguments) => $@"if exist .gpustick\gpu\{gpu}\gpu.exe (.gpustick\gpu\{gpu}\gpu.exe there {arguments}) else (echo {ThereWords.Missing})";

    private SshLink Open(string command) => SshLink.Open("ssh.exe", pc.Ssh(store.KnownHosts, command));

    /// <summary>Starts the test. If that PC doesn't have this version of gpu yet, it gets that first.</summary>
    private async Task<ThereNews> Begin(ThereHello hello)
    {
        var news = await Start(hello);
        if (news.Problem != ThereWords.Missing)
        {
            return news;
        }

        var problem = await Install();
        news = problem.Length > 0 ? Problem(problem) : await Start(hello);
        return problem.Length > 0 || news.Problem == ThereWords.Missing
            ? Problem($"GPU Stick can't copy itself there: {news.Problem}.")
            : news;
    }

    /// <summary>Copies what is new, starts the test, and follows it.</summary>
    private async Task<ThereNews> Start(ThereHello hello)
    {
        using var start = Open(Gpu("start"));
        try
        {
            // Without gpu there, nobody reads this.
            await start.Send(w => w.Send(hello, CancellationToken.None));
        }
        catch (IOException)
        {
            // What it says itself tells why.
        }

        var welcome = await Read<ThereWelcome>(start, FirstAnswer);
        if (welcome.IsValid)
        {
            answeredAt = Stopwatch.GetTimestamp();
            return welcome.Value.Problem.Length > 0 ? Problem(welcome.Value.Problem) : await Send(start, hello, welcome.Value);
        }

        var said = welcome.Messages.First().Message;
        if (said == ThereWords.Missing)
        {
            return Problem(said);
        }

        var reason = await start.End(Beat);
        return Problem($"GPU Stick can't get in: {(reason.Length > 0 ? reason : said.TrimEnd('.'))}.");
    }

    /// <summary>Puts gpu on the second PC. Another session may be doing the same; then the first one counts.</summary>
    private async Task<string> Install()
    {
        say("Copying GPU Stick to the second PC. That is only needed after an update.");
        var draft = $"{gpu}-{job.Value:N}";
        using (var make = Open($@"mkdir .gpustick\gpu\{draft}"))
        {
            if (await make.End(FirstAnswer) is { Length: > 0 } problem)
            {
                return problem;
            }
        }

        using (var copy = SshLink.Open("scp.exe", pc.Scp(store.KnownHosts, ForThere, $".gpustick/gpu/{draft}/gpu.exe")))
        {
            if (await copy.End(CopyTime) is { Length: > 0 } problem)
            {
                return problem;
            }
        }

        using var name = Open($@"cd .gpustick\gpu && ren {draft} {gpu}");
        _ = await name.End(FirstAnswer);
        return string.Empty;
    }

    private async Task<ThereNews> Send(SshLink start, ThereHello hello, ThereWelcome welcome)
    {
        var files = hello.Bundles.SelectMany(b => b.Files).ToArray();
        var size = welcome.Needed.Sum(n => files[n].Size);
        if (size > MostToCopy)
        {
            return Problem($"{Words.Memory(size / (1024d * 1024 * 1024))} of files would have to go there first.");
        }

        var paths = luggage.Paths(hello);
        return await FollowWhile(start, t => SendFiles(start, luggage.Unpack(welcome), [.. welcome.Needed.Select(n => paths[n])], t));
    }

    /// <summary>Follows the test while something else goes the other way.</summary>
    private async Task<ThereNews> FollowWhile(SshLink link, Func<CancellationToken, Task> send)
    {
        tellToStop = () => Stop(link);
        using var hangUp = new CancellationTokenSource();
        var sending = send(hangUp.Token);
        var news = await Follow(link);
        await hangUp.CancelAsync();
        link.HangUp();
        await sending;
        return news;
    }

    /// <summary>Connects again, and goes on where it was.</summary>
    private async Task<ThereNews> Resume()
    {
        using var again = Open(Gpu(string.Create(CultureInfo.InvariantCulture, $"follow {job.Value:N} {outputSeen} {errorsSeen}")));
        return await FollowWhile(again, t => StillHere(again, t));
    }

    private static async Task SendFiles(SshLink to, ThereStart start, IReadOnlyList<string> paths, CancellationToken cancellation)
    {
        try
        {
            await to.Send(async w =>
            {
                await w.Send(start, cancellation);
                foreach (var path in paths)
                {
                    await SendFile(w, path, cancellation);
                }
            });
            await StillHere(to, cancellation);
        }
        catch (Exception ex) when (ex is IOException or OperationCanceledException)
        {
            // The connection is gone. Whoever reads from it notices that too.
        }
    }

    private static async Task SendFile(Wire wire, string path, CancellationToken cancellation)
    {
        // In memory, because the size goes first, and a file can still change.
        var contents = File.Exists(path) ? await File.ReadAllBytesAsync(path, cancellation) : default;
        await wire.WriteLine(File.Exists(path) ? contents.Length.ToString(CultureInfo.InvariantCulture) : "-1", cancellation);
        await wire.Write(contents, cancellation);
    }

    /// <summary>Shows that the session is still there. Without that, the test there stops after a while.</summary>
    private static async Task StillHere(SshLink to, CancellationToken cancellation)
    {
        try
        {
            while (true)
            {
                await to.Send(w => w.WriteLine(ThereWords.StillHere, cancellation));
                await Task.Delay(Beat, cancellation);
            }
        }
        catch (Exception ex) when (ex is IOException or OperationCanceledException)
        {
            // The connection is gone. Whoever reads from it notices that too.
        }
    }

    /// <summary>Passes the output on, until the test is done or the connection is gone.</summary>
    private async Task<ThereNews> Follow(SshLink from)
    {
        while (await Read<ThereNews>(from, Silence) is { IsValid: true } read)
        {
            var news = read.Value;
            answeredAt = Stopwatch.GetTimestamp();
            if (isGap && news.Problem.Length == 0)
            {
                isGap = false;
                say("Connected again.");
            }

            await output.WriteAsync(news.Output);
            await errors.WriteAsync(news.Errors);
            outputSeen += news.Output.Length;
            errorsSeen += news.Errors.Length;
            if (news.IsDone || news.Problem.Length > 0)
            {
                await Thank(from);
                return news;
            }

            if (Stopwatch.GetElapsedTime(toldAt) >= Beat)
            {
                toldAt = Stopwatch.GetTimestamp();
                await alive(news.Memory);
            }
        }

        return Lost;
    }

    /// <summary>Lets that PC remove the output. It does that by itself after a day when this doesn't arrive.</summary>
    private static async Task Thank(SshLink from)
    {
        try
        {
            await from.Send(w => w.WriteLine(ThereWords.GotAll, CancellationToken.None));
            _ = await from.End(Beat);
        }
        catch (IOException)
        {
            // It has hung up already.
        }
    }

    private static async Task<Result<T>> Read<T>(SshLink from, TimeSpan limit)
    {
        try
        {
            return await from.Wire.Read<T>(CancellationToken.None).WaitAsync(limit);
        }
        catch (Exception ex) when (ex is IOException or TimeoutException)
        {
            return Result.WithMessages<T>(ValidationMessage.Error(ex is TimeoutException ? "It doesn't answer." : ex.Message.TrimEnd('.')));
        }
    }
}
