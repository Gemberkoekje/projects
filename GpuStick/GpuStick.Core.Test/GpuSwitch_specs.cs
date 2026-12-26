namespace GpuStick.Core.Test;

public sealed class GpuSwitch_specs
{
    private static readonly DateTimeOffset Noon = new(2026, 12, 26, 12, 00, 00, TimeSpan.FromHours(1));

    [Test]
    public void turning_it_on_remembers_when()
        => Switch(false, Noon).Turn(true, Noon.AddMinutes(5)).Should().Be(Switch(true, Noon.AddMinutes(5)));

    [Test]
    public void turning_it_on_twice_keeps_the_first_time()
        => Switch(true, Noon).Turn(true, Noon.AddMinutes(5)).Should().Be(Switch(true, Noon));

    private static GpuSwitch Switch(bool on, DateTimeOffset since) => new() { IsOn = on, Since = since };
}
