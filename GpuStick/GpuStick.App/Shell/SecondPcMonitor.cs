using System.ComponentModel;
using System.Diagnostics;
using System.Net.Sockets;

namespace GpuStick.App.Shell;

/// <summary>
/// Looks whether the second PC is on, and keeps asking for its memory while it is. That goes through one lasting connection,
/// because a new one for each question costs that PC far more than the question itself.
/// </summary>
/// <param name="pc">The second PC.</param>
/// <param name="knownHosts">The path of the file with its key.</param>
/// <param name="clock">Gives the time.</param>
/// <param name="publish">Receives each new status, on a background thread.</param>
internal sealed class SecondPcMonitor(SecondPc pc, string knownHosts, TimeProvider clock, Action<SecondPcStatus> publish) : IDisposable
{
    /// <summary>
    /// Answers each line it gets with all memory and the free memory, in bytes. It ends when the connection does, because then
    /// no more lines come. It has to be $input: when PowerShell gets a command, it reads the lines itself, so [Console]::In
    /// waits forever, also after the connection is gone.
    /// </summary>
    private const string Answer = "powershell -NoProfile -NonInteractive -Command \"Add-Type -AssemblyName Microsoft.VisualBasic; $pc = New-Object Microsoft.VisualBasic.Devices.ComputerInfo; $input | ForEach-Object { [Console]::Out.WriteLine([string]$pc.TotalPhysicalMemory + ' ' + $pc.AvailablePhysicalMemory) }\"";

    private const int SshPort = 22;

    private static readonly string Ssh = Path.Combine(Environment.SystemDirectory, "OpenSSH", "ssh.exe");

    private static readonly TimeSpan Pace = TimeSpan.FromSeconds(2);

    /// <summary>How long to wait before looking again whether it is on.</summary>
    private static readonly TimeSpan Retry = TimeSpan.FromSeconds(10);

    /// <summary>How long it may take to answer that it is there. Finding a PC by its name takes a few seconds.</summary>
    private static readonly TimeSpan Knock = TimeSpan.FromSeconds(6);

    /// <summary>How long the first answer may take: PowerShell has to start, and that PC may have just been turned on.</summary>
    private static readonly TimeSpan FirstAnswer = TimeSpan.FromSeconds(30);

    /// <summary>How long it may be silent after that, before it counts as gone.</summary>
    private static readonly TimeSpan Silence = TimeSpan.FromSeconds(10);

    private readonly CancellationTokenSource stop = new();

    /// <summary>Starts looking. Call it once.</summary>
    /// <returns>A task that ends when the monitor is disposed, and fails when something unexpected goes wrong.</returns>
    public Task Run() => Task.Run(() => Loop(stop.Token), CancellationToken.None);

    /// <inheritdoc />
    public void Dispose()
    {
        stop.Cancel();
        stop.Dispose();
    }

    private async Task Loop(CancellationToken cancellation)
    {
        try
        {
            while (true)
            {
                if (!await IsThere(cancellation).ConfigureAwait(false))
                {
                    publish(SecondPcStatus.Off);
                }
                else if (await Follow(cancellation).ConfigureAwait(false))
                {
                    // It was there until now. Look right away whether it is off, or only lost the connection.
                    continue;
                }

                await Task.Delay(Retry, clock, cancellation).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            // The app is closing.
        }
    }

    /// <summary>Looks whether something answers, without starting a program for it: usually that PC is off.</summary>
    private async Task<bool> IsThere(CancellationToken cancellation)
    {
        using var client = new TcpClient();
        try
        {
            await client.ConnectAsync(pc.Address, SshPort, cancellation).AsTask().WaitAsync(Knock, clock, cancellation).ConfigureAwait(false);
            return true;
        }
        catch (TimeoutException)
        {
            return false;
        }
        catch (SocketException ex)
        {
            // A PC that refuses is on. ssh then says what is wrong.
            return ex.SocketErrorCode == SocketError.ConnectionRefused;
        }
    }

    /// <summary>Connects, and asks for the memory until the connection is gone.</summary>
    /// <returns>True when it answered at least once.</returns>
    private async Task<bool> Follow(CancellationToken cancellation)
    {
        using var ssh = new Process { StartInfo = Start() };
        var answered = false;
        try
        {
            ssh.Start();
            var words = ssh.StandardError.ReadToEndAsync(cancellation);
            while (await Ask(ssh, answered ? Silence : FirstAnswer, cancellation).ConfigureAwait(false) is { IsValid: true } memory)
            {
                answered = true;
                publish(SecondPcStatus.On(memory.Value));
                await Task.Delay(Pace, clock, cancellation).ConfigureAwait(false);
            }

            if (!answered)
            {
                End(ssh);
                publish(SecondPcStatus.NoEntry(await words.WaitAsync(Silence, clock, cancellation).ConfigureAwait(false)));
            }
        }
        catch (Win32Exception ex)
        {
            publish(SecondPcStatus.NoEntry($"{Ssh}: {ex.Message}"));
        }
        finally
        {
            End(ssh);
        }

        return answered;
    }

    private async Task<Result<PcMemory>> Ask(Process ssh, TimeSpan limit, CancellationToken cancellation)
    {
        try
        {
            await ssh.StandardInput.WriteAsync("\n".AsMemory(), cancellation).ConfigureAwait(false);
            var answer = await ssh.StandardOutput.ReadLineAsync(cancellation).AsTask().WaitAsync(limit, clock, cancellation).ConfigureAwait(false);
            return SecondPcStatus.Read(answer ?? string.Empty);
        }
        catch (Exception ex) when (ex is IOException or TimeoutException)
        {
            return Result.WithMessages<PcMemory>(ValidationMessage.Error(ex.Message));
        }
    }

    /// <summary>Ends ssh. When the app itself ends without this, ssh loses its input, and that ends it too.</summary>
    private static void End(Process ssh)
    {
        try
        {
            ssh.Kill();
        }
        catch (InvalidOperationException)
        {
            // It never started.
        }
    }

    private ProcessStartInfo Start() => new(Ssh, pc.Ssh(knownHosts, Answer))
    {
        CreateNoWindow = true,
        UseShellExecute = false,
        RedirectStandardInput = true,
        RedirectStandardOutput = true,
        RedirectStandardError = true,
    };
}
