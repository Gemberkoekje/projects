using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace GpuStick.Core.Second;

/// <summary>
/// What gpu on both PCs says to each other through ssh: lines of JSON, and the contents of files in between. One may read
/// while another one writes; apart from that it is not thread safe.
/// </summary>
/// <param name="input">Where it reads.</param>
/// <param name="output">Where it writes.</param>
public sealed class Wire(Stream input, Stream output)
{
    private readonly byte[] buffer = new byte[64 * 1024];
    private int start;
    private int end;

    /// <summary>Reads a line.</summary>
    /// <param name="cancellation">Stops waiting for it.</param>
    /// <returns>The line, without its end; empty when the other side has hung up.</returns>
    public async Task<string> ReadLine(CancellationToken cancellation)
    {
        using var line = new MemoryStream();
        while (true)
        {
            var length = Array.IndexOf(buffer, (byte)'\n', start, end - start) - start;
            var found = length >= 0;
            await line.WriteAsync(buffer.AsMemory(start, found ? length : end - start), cancellation).ConfigureAwait(false);
            start = found ? start + length + 1 : end;
            if (found || !await Fill(cancellation).ConfigureAwait(false))
            {
                return found ? Encoding.UTF8.GetString(line.GetBuffer(), 0, (int)line.Length).TrimEnd('\r') : string.Empty;
            }
        }
    }

    /// <summary>Reads a message.</summary>
    /// <typeparam name="T">The kind of message.</typeparam>
    /// <param name="cancellation">Stops waiting for it.</param>
    /// <returns>The message, or a message of what is wrong when something else came.</returns>
    public async Task<Result<T>> Read<T>(CancellationToken cancellation)
    {
        var line = await ReadLine(cancellation).ConfigureAwait(false);
        if (line.Length == 0)
        {
            return Result.WithMessages<T>(ValidationMessage.Error("The connection ended."));
        }

        try
        {
            if (JsonSerializer.Deserialize<T>(line) is { } message)
            {
                return Result.For(message);
            }
        }
        catch (JsonException)
        {
            // Something else said something, such as the command prompt there.
        }

        return Result.WithMessages<T>(ValidationMessage.Error(line));
    }

    /// <summary>Reads bytes that follow a line.</summary>
    /// <param name="target">Where they go.</param>
    /// <param name="count">How many.</param>
    /// <param name="progress">Called after each part.</param>
    /// <param name="cancellation">Stops waiting for them.</param>
    /// <returns>A task that ends when they are all there.</returns>
    /// <exception cref="EndOfStreamException">When the other side hangs up before that.</exception>
    public async Task ReadTo(Stream target, long count, Func<Task> progress, CancellationToken cancellation)
    {
        while (count > 0)
        {
            if (start == end && !await Fill(cancellation).ConfigureAwait(false))
            {
                throw new EndOfStreamException("The connection ended during the copying.");
            }

            var part = (int)Math.Min(count, end - start);
            await target.WriteAsync(buffer.AsMemory(start, part), cancellation).ConfigureAwait(false);
            start += part;
            count -= part;
            await progress().ConfigureAwait(false);
        }
    }

    /// <summary>Writes a message.</summary>
    /// <typeparam name="T">The kind of message.</typeparam>
    /// <param name="message">The message.</param>
    /// <param name="cancellation">Stops trying.</param>
    /// <returns>A task that ends when it is sent.</returns>
    public Task Send<T>(T message, CancellationToken cancellation) => WriteLine(JsonSerializer.Serialize(message), cancellation);

    /// <summary>Writes a line.</summary>
    /// <param name="line">The line.</param>
    /// <param name="cancellation">Stops trying.</param>
    /// <returns>A task that ends when it is sent.</returns>
    public Task WriteLine(string line, CancellationToken cancellation) => Write(Encoding.UTF8.GetBytes(line + "\n"), cancellation);

    /// <summary>Writes bytes.</summary>
    /// <param name="bytes">The bytes.</param>
    /// <param name="cancellation">Stops trying.</param>
    /// <returns>A task that ends when they are sent.</returns>
    public async Task Write(ReadOnlyMemory<byte> bytes, CancellationToken cancellation)
    {
        await output.WriteAsync(bytes, cancellation).ConfigureAwait(false);
        await output.FlushAsync(cancellation).ConfigureAwait(false);
    }

    private async Task<bool> Fill(CancellationToken cancellation)
    {
        start = 0;
        end = await input.ReadAsync(buffer, cancellation).ConfigureAwait(false);
        return end > 0;
    }
}
