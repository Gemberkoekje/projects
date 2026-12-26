using System.Diagnostics;
using System.IO.Pipes;
using System.Text;

namespace GpuStick.Cli;

/// <summary>
/// The connection to the app. While it is open, the app keeps the job in line, or keeps the GPU for it.
/// Not thread safe.
/// </summary>
internal sealed class Connection : IDisposable
{
    private readonly List<Wire> open = [];

    /// <summary>Connects, again if need be, and sends a first message.</summary>
    /// <param name="first">The message.</param>
    /// <param name="patience">How long to keep trying; it tries at least once.</param>
    /// <returns>False when the app isn't running.</returns>
    public async Task<bool> Open(ClientMessage first, TimeSpan patience)
    {
        var since = Stopwatch.GetTimestamp();
        do
        {
            Dispose();
            open.Add(new Wire());
            if (await open[0].Connect() && await open[0].Send(first))
            {
                return true;
            }
        }
        while (Stopwatch.GetElapsedTime(since) < patience);

        Dispose();
        return false;
    }

    /// <summary>Sends a message.</summary>
    /// <param name="message">The message.</param>
    /// <returns>False when the app is gone.</returns>
    public async Task<bool> Send(ClientMessage message) => open.Count > 0 && await open[0].Send(message);

    /// <summary>Waits for the next message.</summary>
    /// <returns>The message, or nothing when the app is gone.</returns>
    public async Task<IReadOnlyList<ServerMessage>> Receive() => open.Count > 0 ? await open[0].Receive() : [];

    /// <summary>Hangs up.</summary>
    public void Dispose()
    {
        open.ForEach(w => w.Dispose());
        open.Clear();
    }

    /// <summary>One pipe to the app. A broken one can't be used again.</summary>
    private sealed class Wire : IDisposable
    {
        private readonly NamedPipeClientStream pipe = new(".", AppFolder.Id, PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        private readonly StreamReader reader;

        public Wire() => reader = new StreamReader(pipe, leaveOpen: true);

        public async Task<bool> Connect()
        {
            try
            {
                await pipe.ConnectAsync(TimeSpan.FromSeconds(1), CancellationToken.None);
                return true;
            }
            catch (Exception ex) when (ex is TimeoutException or IOException or UnauthorizedAccessException)
            {
                return false;
            }
        }

        public async Task<bool> Send(ClientMessage message)
        {
            try
            {
                await pipe.WriteAsync(Encoding.UTF8.GetBytes(message.ToLine() + "\n"));
                return true;
            }
            catch (IOException)
            {
                return false;
            }
        }

        public async Task<IReadOnlyList<ServerMessage>> Receive()
        {
            try
            {
                return await reader.ReadLineAsync() is { } line ? [ServerMessage.FromLine(line)] : [];
            }
            catch (IOException)
            {
                return [];
            }
        }

        public void Dispose()
        {
            reader.Dispose();
            pipe.Dispose();
        }
    }
}
