using GemberFit.Api.Auth;
using Microsoft.Extensions.Configuration;

namespace GemberFit.test.Web;

public sealed class DeviceToken_specs
{
    [TestCase("")]
    [TestCase("   ")]
    [TestCase("too-short-for-a-device-token")]
    public void the_API_does_not_start_without_a_long_token(string token)
    {
        var configuration = Config(token);

        var start = () => DeviceToken.FromConfiguration(configuration);

        start.Should().Throw<InvalidOperationException>().WithMessage("*Auth:DeviceToken*");
    }

    [Test]
    public void only_the_configured_token_matches()
    {
        var token = DeviceToken.FromConfiguration(Config(Fixtures.Token));

        token.Matches(Fixtures.Token).Should().BeTrue();
        token.Matches(Fixtures.Token + "x").Should().BeFalse();
        token.Matches(string.Empty).Should().BeFalse();
    }

    private static IConfiguration Config(string token)
        => new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string> { ["Auth:DeviceToken"] = token }).Build();
}
