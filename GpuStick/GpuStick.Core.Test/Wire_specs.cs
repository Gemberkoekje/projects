using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace GpuStick.Core.Test;

public sealed class Wire_specs
{
    [Test]
    public async Task reads_lines_and_files_from_one_stream()
    {
        // The file is longer than what is read in one go, and has line ends of its own.
        var file = Encoding.ASCII.GetBytes(string.Concat(Enumerable.Repeat("line\n", 40_000)));
        using var input = new MemoryStream([.. "first\n"u8, .. file, .. "last\r\n"u8]);
        var wire = new Wire(input, Stream.Null);
        using var copy = new MemoryStream();

        (await wire.ReadLine(CancellationToken.None)).Should().Be("first");
        await wire.ReadTo(copy, file.Length, () => Task.CompletedTask, CancellationToken.None);
        copy.ToArray().Should().Equal(file);
        (await wire.ReadLine(CancellationToken.None)).Should().Be("last");
        (await wire.ReadLine(CancellationToken.None)).Should().BeEmpty();
    }

    [Test]
    public async Task does_not_take_half_a_line_for_a_message()
    {
        using var input = new MemoryStream("{\"Memory\":1}\n{\"Mem"u8.ToArray());
        var wire = new Wire(input, Stream.Null);

        (await wire.Read<ThereNews>(CancellationToken.None)).Value.Memory.Should().Be(1);
        (await wire.Read<ThereNews>(CancellationToken.None)).IsValid.Should().BeFalse();
    }

    [Test]
    public async Task says_what_came_instead_of_a_message()
    {
        using var input = new MemoryStream("The system cannot find the path specified.\n"u8.ToArray());
        var wire = new Wire(input, Stream.Null);

        (await wire.Read<ThereNews>(CancellationToken.None)).Messages.Single().Message.Should().Be("The system cannot find the path specified.");
    }

    [Test]
    public async Task notices_that_a_file_stops_halfway()
    {
        using var input = new MemoryStream(new byte[10]);
        var wire = new Wire(input, Stream.Null);

        await wire.Invoking(w => w.ReadTo(Stream.Null, 11, () => Task.CompletedTask, CancellationToken.None)).Should().ThrowAsync<EndOfStreamException>();
    }

    [Test]
    public async Task news_survives_the_trip()
    {
        using var sent = new MemoryStream();
        var news = new ThereNews { Output = new byte[] { 0, 10, 13, 255 }, Memory = 3.5, IsDone = true, ExitCode = -1, MostMemory = 4 };
        await new Wire(Stream.Null, sent).Send(news, CancellationToken.None);
        sent.Position = 0;

        var received = (await new Wire(sent, Stream.Null).Read<ThereNews>(CancellationToken.None)).Value;
        received.Output.ToArray().Should().Equal(0, 10, 13, 255);
        (received with { Output = default, Errors = default }).Should().Be(news with { Output = default, Errors = default });
    }
}
