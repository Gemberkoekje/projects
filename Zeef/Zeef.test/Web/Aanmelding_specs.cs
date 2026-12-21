using Zeef.WebApp;

namespace Zeef.test.Web;

public sealed class Aanmelding_specs
{
    [TestCase("geheim", true)]
    [TestCase("Geheim", false)]
    [TestCase("geheim ", false)]
    [TestCase("", false)]
    [TestCase("een veel langer wachtwoord dan het ingestelde", false)]
    public void only_the_configured_password_signs_in(string typed, bool signsIn)
    {
        Aanmelding.Klopt(typed, "geheim").Should().Be(signsIn);
    }
}
