using System.Text.Json;

namespace Kl.Core.Tests;

public sealed class TemplateContractTests
{
    internal static string Fixtures => Path.Combine(AppContext.BaseDirectory, "templates");

    [Theory]
    [InlineData("classic")]
    [InlineData("cycle")]
    public void SameReaderChecksBothPackagesAndPins(string id)
    {
        string dir = Path.Combine(Fixtures, id);
        byte[] bytes = File.ReadAllBytes(Path.Combine(dir, TemplateManifest.FileName));
        var m = TemplateManifest.Parse(bytes, new(0, 8, 2));
        var package = new InstalledTemplate(m, Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(bytes)));
        var project = KedProject.View(Path.Combine(dir, "content"), ProjectManifest.New(id, ProjectTemplate.From(package)));
        package.Check(project, project.Manifest.Binding);
        Assert.True(project.Story!.HasGame);
        Assert.Equal("ked-template-" + id, m.TemplateId);
        Assert.Throws<InvalidDataException>(() => TemplateManifest.Parse(bytes, new(0, 8, 1)));
        Assert.Throws<InvalidDataException>(() => TemplateManifest.Parse(JsonSerializer.SerializeToUtf8Bytes(
            m with { SaveVersion = 2 }, ContractJson.Options), new(0, 8, 2)));
    }

    [Theory]
    [InlineData("Player/sample-project/ked-project.json")]
    [InlineData("Player/secret/saves/entry.json")]
    [InlineData("Player/player-request.json")]
    [InlineData("Player/Original.vnproject.json")]
    [InlineData("Starter/stories/work/../other")]
    public void RefusePrivateOrUnsafeEntriesEvenWhenListed(string path)
        => Assert.Throws<InvalidDataException>(() => TemplateManifest.CheckPath(path));

    [Fact]
    public void RefuseUntrustedPathsCommandsAndLegacyExtensions()
    {
        Assert.Throws<InvalidDataException>(() => TemplateManifest.Parse(File.ReadAllBytes(Path.Combine(Fixtures, "invalid-path.json")), default));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<ProjectManifest>(File.ReadAllBytes(Path.Combine(Fixtures, "invalid-selection.json")), ContractJson.Options));
        Assert.Equal(2, KedProject.KnownFormat);
    }
}
