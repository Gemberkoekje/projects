namespace GpuStick.Core.Test;

public sealed class SecondPc_specs
{
    private static readonly SecondPc Pc = new() { Address = "other-pc", Account = "tests", Key = @"C:\Users\Me\.ssh\id" };

    [Test]
    public void only_lets_in_the_pc_with_the_known_key() => Pc.Ssh(@"C:\Users\My Name\known_hosts", "echo hi").Should()
        .Contain("StrictHostKeyChecking=yes")
        .And.Contain("HostKeyAlias=second-pc")
        .And.Contain("UserKnownHostsFile=\"C:\\Users\\My Name\\known_hosts\"");

    [Test]
    public void never_asks_for_a_password() => Pc.Ssh("known_hosts", "echo hi").Should().Contain("BatchMode=yes");

    [Test]
    public void uses_only_its_own_key_and_account()
        => Pc.Ssh("known_hosts", "echo hi").Should().ContainInConsecutiveOrder("-F", "none", "-i", @"C:\Users\Me\.ssh\id", "-l", "tests", "-o", "IdentitiesOnly=yes");

    [Test]
    public void an_address_is_never_read_as_an_option()
        => (Pc with { Address = "-oProxyCommand=calc" }).Ssh("known_hosts", "echo hi").Should().EndWith(["--", "-oProxyCommand=calc", "echo hi"]);
}
