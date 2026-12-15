using GemberMarket.Core.Text;

namespace GemberMarket.Core.Tests;

public sealed class TextTemplateTests
{
    [Fact]
    public void FillReplacesEveryTokenItKnows() =>
        Assert.Equal(
            "Kevin: via Ringweg, about 35 min",
            TextTemplate.Fill("{driver}: via {road}, about {minutes} min", ("driver", "Kevin"), ("road", "Ringweg"), ("minutes", "35")));

    [Fact]
    public void FillLeavesUnknownTokensAndStrayBracesAlone() =>
        Assert.Equal("Tom {mood} at {", TextTemplate.Fill("{driver} {mood} at {", ("driver", "Tom")));

    [Fact]
    public void TokensAreListedInOrder() =>
        Assert.Equal(["driver", "road", "driver"], TextTemplate.Tokens("{driver} on {road}, {driver}"));

    [Fact]
    public void UnknownTokensAreTheOnesNotAllowed() =>
        Assert.Equal(["mood"], TextTemplate.UnknownTokens("{driver} {mood} {mood}", "driver", "road"));
}
