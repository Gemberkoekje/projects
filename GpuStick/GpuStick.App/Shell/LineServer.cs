using System.IO.Pipes;
using System.Text;

namespace GpuStick.App.Shell;

/// <summary>
/// Listens for the gpu command on a named pipe that only this user can open. Started on the UI thread, it stays
/// there between waits, so it can use the <see cref="LineControl" /> and the <see cref="WatchControl" /> directly.
/// </summary>
/// <param name="line">The line.</param>
/// <param name="watch">Warns sessions.</param>
/// <param name="status">Describes how things are, for "gpu status".</param>
internal sealed class LineServer(LineControl line, WatchControl watch, Func<string> status) : IDisposable
{
    private readonly CancellationTokenSource stop = new();
    private readonly TaskCompletionSource broken = new();

    /// <summary>Listens until the server is disposed.</summary>
    /// <returns>A task that ends then, or fails when something unexpected goes wrong with a session.</returns>
    public async Task Run()
    {
        while (!stop.IsCancellationRequested)
        {
            // One pipe waits for a session at any time; when it gets one, the next pipe starts to wait.
            var connected = new TaskCompletionSource();
            _ = Watch(Serve(connected), connected);
            await await Task.WhenAny(connected.Task, broken.Task);
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        stop.Cancel();
        stop.Dispose();
    }

    private async Task Watch(Task serving, TaskCompletionSource connected)
    {
        await serving.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing | ConfigureAwaitOptions.ContinueOnCapturedContext);
        if (serving.IsFaulted)
        {
            broken.TrySetException(serving.Exception.InnerExceptions);
        }

        connected.TrySetResult();
    }

    private async Task Serve(TaskCompletionSource connected)
    {
        await using var pipe = new NamedPipeServerStream(AppFolder.Id, PipeDirection.InOut, NamedPipeServerStream.MaxAllowedServerInstances, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly, 4096, 4096);
        try
        {
            await pipe.WaitForConnectionAsync(stop.Token);
        }
        catch (Exception ex) when (ex is IOException or OperationCanceledException)
        {
            // It hung up before we answered, or the app is closing.
            return;
        }

        connected.SetResult();
        await Listen(pipe);
    }

    private async Task Listen(NamedPipeServerStream pipe)
    {
        using var reader = new StreamReader(pipe, leaveOpen: true);
        var sending = Task.CompletedTask;
        var job = default(JobId);
        var how = "stopped";
        var most = 0d;
        var session = default(SessionId);
        Action<ServerMessage> answer = Send;

        try
        {
            while (await reader.ReadLineAsync(stop.Token) is { } text)
            {
                var message = ClientMessage.FromLine(text);
                switch (message.Kind)
                {
                    case ClientMessageKind.Status:
                        Send(new ServerMessage { Verdict = Verdict.None, Text = status() });
                        await sending;
                        return;

                    case ClientMessageKind.Run when message.Job is not null && job == default:
                        job = message.Job.Id;
                        line.Join(message.Job, answer);
                        break;

                    case ClientMessageKind.Watch when message.Session.IsKnown && !session.IsKnown:
                        session = message.Session;
                        watch.Join(session, answer);
                        break;

                    case ClientMessageKind.Back when message.Job is not null && message.Job.Id == job:
                        line.Return(message.Job, message.Reason);
                        break;

                    case ClientMessageKind.Processes when message.MemoryThere > 0:
                        line.Take(job, message.MemoryThere);
                        break;

                    case ClientMessageKind.Processes:
                        line.Take(job, message.Processes);
                        break;

                    case ClientMessageKind.Done:
                        how = $"done with exit code {message.ExitCode.ToString(CultureInfo.InvariantCulture)}";
                        most = message.MostMemory;
                        break;

                    default:
                        break;
                }
            }
        }
        catch (Exception ex) when (ex is IOException or OperationCanceledException)
        {
            // The session is gone, or the app is closing.
        }
        finally
        {
            line.Leave(job, how, most);
            watch.Leave(session, answer);
        }

        void Send(ServerMessage message) => sending = SendAfter(sending, pipe, message);
    }

    /// <summary>Sends in order, without making the window wait for a session that doesn't listen.</summary>
    private static async Task SendAfter(Task before, NamedPipeServerStream pipe, ServerMessage message)
    {
        await before;
        try
        {
            await pipe.WriteAsync(Encoding.UTF8.GetBytes(message.ToLine() + "\n"));
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or OperationCanceledException)
        {
            // The session is gone; reading from it notices that too.
        }
    }
}
