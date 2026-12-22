using System.Xml.Linq;
using GemberMarket.Core.Map;

namespace GemberMarket.Core.Tests;

/// <summary>Guards the architecture rules that the build alone doesn't enforce (BUILD_BRIEF §5.1).</summary>
public sealed class ProjectStructureTests
{
    [Fact]
    public void CoreNeverReferencesGodot()
    {
        var references = typeof(RoadMap).Assembly.GetReferencedAssemblies();

        Assert.DoesNotContain(references, r => r.Name is not null && r.Name.StartsWith("Godot", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void CoreProjectHasNoPackageOrProjectReferences()
    {
        var project = XDocument.Load(Path.Combine(RepoPaths.Root, "src", "GemberMarket.Core", "GemberMarket.Core.csproj"));

        Assert.Empty(project.Descendants("PackageReference"));
        Assert.Empty(project.Descendants("ProjectReference"));
    }

    [Fact]
    public void AllProjectsShareTheGodotProjectsTargetFramework()
    {
        var godot = TargetFramework(Path.Combine("game", "GemberMarket.Godot.csproj"));

        Assert.Equal("net10.0", godot);
        Assert.Equal(godot, TargetFramework(Path.Combine("src", "GemberMarket.Core", "GemberMarket.Core.csproj")));
        Assert.Equal(godot, TargetFramework(Path.Combine("src", "GemberMarket.Core.Tests", "GemberMarket.Core.Tests.csproj")));
        Assert.Equal(godot, TargetFramework(Path.Combine("src", "GemberMarket.Cli", "GemberMarket.Cli.csproj")));
        Assert.Equal(godot, TargetFramework(Path.Combine("src", "GemberMarket.StreetLife", "GemberMarket.StreetLife.csproj")));
        Assert.Equal(godot, TargetFramework(Path.Combine("src", "GemberMarket.StreetLife.Tests", "GemberMarket.StreetLife.Tests.csproj")));
    }

    [Fact]
    public void EveryCoreEnumHasAnEmptyValue()
    {
        var enums = typeof(RoadMap).Assembly.GetTypes().Where(t => t.IsEnum && t.IsPublic).ToList();

        Assert.NotEmpty(enums);
        Assert.All(enums, e => Assert.Equal("None", Enum.GetName(e, 0)));
    }

    private static string TargetFramework(string relativePath)
    {
        var project = XDocument.Load(Path.Combine(RepoPaths.Root, relativePath));
        var element = project.Descendants("TargetFramework").FirstOrDefault();

        Assert.NotNull(element);
        return element.Value.Trim();
    }
}
