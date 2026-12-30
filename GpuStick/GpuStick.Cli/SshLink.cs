using System.ComponentModel;
using System.Diagnostics;

namespace GpuStick.Cli;

/// <summary>
/// One connection with the second PC, and the command that runs there for as long as it lasts. Several threads may send.
/// </summary>
internal sealed class SshLink : IDisposable
{
    private readonly Process ssh;
    private readonly Task<string> words;
    private readonly SemaphoreSlim sending = new(1);

    private SshLink(Process ssh)
    {
        this.ssh = ssh;
        words = ssh.StandardError.ReadToEndAsync();
        Wire = new Wire(ssh.StandardOutput.BaseStream, ssh.StandardInput.BaseStream);
    }

    /// <summary>What the command there says. Send through <see cref="Send" />.</summary>
    public Wire Wire { get; }

    /// <summary>Connects.</summary>
    /// <param name="program">ssh.exe or scp.exe.</param>
    /// <param name="arguments">Its arguments.</param>
    /// <returns>The connection. Whether it works shows when something comes back.</returns>
    /// <exception cref="Win32Exception">When this PC doesn't have the program.</exception>
    public static SshLink Open(string program, IReadOnlyList<string> arguments)
    {
        var ssh = new Process
        {
            StartInfo = new ProcessStartInfo(Path.Combine(SecondPc.Programs, program), arguments)
            {
                // Without a window of its own, Ctrl+C would end it before we can say that the test must stop.
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            },
        };
        try
        {
            ssh.Start();
            return new SshLink(ssh);
        }
        catch
        {
            ssh.Dispose();
            throw;
        }
    }

    /// <summary>Sends something, after what others are sending.</summary>
    /// <param name="write">Writes it.</param>
    /// <returns>A task that ends when it is sent.</returns>
    /// <exception cref="IOException">When the connection is gone.</exception>
    public async Task Send(Func<Wire, Task> write)
    {
        await sending.WaitAsync();
        try
        {
            await write(Wire);
        }
        finally
        {
            sending.Release();
        }
    }

    /// <summary>Waits until the command there has ended by itself.</summary>
    /// <param name="limit">How long to wait.</param>
    /// <returns>What went wrong: the last thing that ssh said, or an empty string when all went well.</returns>
    public async Task<string> End(TimeSpan limit)
    {
        try
        {
            await ssh.WaitForExitAsync().WaitAsync(limit);
            if (ssh.ExitCode == 0)
            {
                return string.Empty;
            }

            var said = (await words.WaitAsync(limit)).Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            return said.LastOrDefault($"exit code {ssh.ExitCode.ToString(CultureInfo.InvariantCulture)}").TrimEnd('.');
        }
        catch (TimeoutException)
        {
            return "it takes too long";
        }
    }

    /// <summary>Ends the connection now. Whoever reads or sends hears that.</summary>
    public void HangUp()
    {
        try
        {
            ssh.Kill();
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception)
        {
            // It has ended by itself.
        }
    }

    /// <summary>Hangs up. Call it when nobody reads or sends any more.</summary>
    public void Dispose()
    {
        HangUp();
        ssh.Dispose();
        sending.Dispose();
    }
}
