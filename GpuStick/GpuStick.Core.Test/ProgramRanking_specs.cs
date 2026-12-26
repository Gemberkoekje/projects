namespace GpuStick.Core.Test;

public sealed class ProgramRanking_specs
{
    private const string ThreeD = "_luid_0x00000000_0x0000D3B2_phys_0_eng_0_engtype_3D";
    private const string Copy = "_luid_0x00000000_0x0000D3B2_phys_0_eng_1_engtype_Copy";
    private const string Memory = "_luid_0x00000000_0x0000D3B2_phys_0";

    private static readonly Dictionary<int, string> Names = new() { [10] = "Chrome", [11] = "Chrome", [20] = "Vista.App", [30] = "Discord" };

    [Test]
    public void puts_the_busiest_program_first()
        => Rank([new("pid_10" + ThreeD, 2), new("pid_20" + ThreeD, 49)], []).Select(p => p.Name).Should().Equal("Vista.App", "Chrome");

    [Test]
    public void adds_up_the_processes_of_a_program()
        => Rank([new("pid_10" + ThreeD, 2), new("pid_11" + ThreeD, 3)], [new("pid_10" + Memory, 100), new("pid_11" + Memory, 50)])
            .Should().Equal(new ProgramUsage { Name = "Chrome", UsagePercent = 5, Memory = 150 });

    [Test]
    public void takes_the_busiest_engine_and_does_not_add_engines_up()
        => Rank([new("pid_20" + ThreeD, 60), new("pid_20" + Copy, 30)], []).Should().Equal(new ProgramUsage { Name = "Vista.App", UsagePercent = 60, Memory = 0 });

    [Test]
    public void orders_idle_programs_by_memory()
        => Rank([new("pid_10" + ThreeD, 0.2), new("pid_30" + ThreeD, 0)], [new("pid_10" + Memory, 100), new("pid_30" + Memory, 900)])
            .Select(p => p.Name).Should().Equal("Discord", "Chrome");

    [Test]
    public void leaves_out_processes_that_are_gone()
        => Rank([new("pid_99" + ThreeD, 80)], [new("pid_99" + Memory, 100)]).Should().BeEmpty();

    [TestCase("pid_4120_luid_0x00000000_0x0000D3B2_phys_0_eng_0_engtype_3D", 4120)]
    [TestCase("pid_4120", 4120)]
    [TestCase("luid_0x00000000_0x0000D3B2_phys_0", 0)]
    [TestCase("pid_x_luid_0", 0)]
    [TestCase("", 0)]
    public void reads_the_process_from_the_counter_name(string instance, int expected)
        => new CounterSample(instance, 1).ProcessId.Should().Be(expected);

    private static IReadOnlyList<ProgramUsage> Rank(IReadOnlyCollection<CounterSample> engines, IReadOnlyCollection<CounterSample> memory)
        => ProgramRanking.Rank(engines, memory, Name);

    private static string Name(int id) => Names.GetValueOrDefault(id, string.Empty);
}
