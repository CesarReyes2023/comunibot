using System.Xml.Linq;

namespace Comunibot.Tests.Architecture;

public class LayerDependencyTests
{
    [Theory]
    [InlineData("Domain", new string[] { })]
    [InlineData("Application", new[] { "Domain" })]
    [InlineData("Infrastructure", new[] { "Application", "Domain" })]
    [InlineData("WhatsApp", new[] { "Application" })]
    [InlineData("Api", new[] { "Application", "Infrastructure", "WhatsApp" })]
    public void ProjectsOnlyReferenceAllowedLayers(string layer, string[] allowed)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Comunibot.sln")))
            directory = directory.Parent;
        Assert.NotNull(directory);
        var project = XDocument.Load(Path.Combine(directory.FullName, "src", $"Comunibot.{layer}", $"Comunibot.{layer}.csproj"));
        foreach (var reference in project.Descendants("ProjectReference"))
        {
            var name = Path.GetFileNameWithoutExtension(reference.Attribute("Include")!.Value.Replace('\\', '/'));
            Assert.Contains(name, allowed.Select(value => $"Comunibot.{value}"));
        }
        if (layer is "Domain" or "Application")
        {
            Assert.Empty(project.Descendants("PackageReference"));
            Assert.Empty(project.Descendants("FrameworkReference"));
            Assert.Equal("Microsoft.NET.Sdk", project.Root!.Attribute("Sdk")!.Value);
        }
    }
}
