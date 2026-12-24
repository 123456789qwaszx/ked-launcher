using System.Text.Json;
using System.Text.Json.Nodes;

namespace Kl.Core.Tests;

public sealed partial class TemplateIntegrationTests
{
    [Fact]
    public void CatalogGroupsVersionsNumericallyAndDoesNotInstallWhileBrowsing()
    {
        Assert.Equal(["Classic", "Cycle"], CatalogTemplate.From(session.TemplateList()).Select(x => x.Info.Name));
        Assert.Empty(session.TemplateList());
        string file = Manifest(classic);
        string original = File.ReadAllText(file);
        foreach (var version in new[] { "1.10.0", "1.2.0" })
        {
            File.WriteAllText(file, original.Replace("1.0.0", version));
            Install(classic);
        }
        var row = CatalogTemplate.From(session.TemplateList()).Single(t => t.Id == CatalogTemplate.Classic);
        Assert.Equal(["1.10.0", "1.2.0"], row.Versions.Select(p => p.Manifest.Version));
        Assert.Empty(session.RecentProjects);
        Assert.Empty(starter.Started);
    }

    [Fact]
    public void SelectedFamilyRejectsOtherInstallerBeforePublishing()
    {
        Assert.Null(session.InstallTemplate(cycle, expectedId: CatalogTemplate.Classic).Package);
        Assert.Empty(session.TemplateList());
        Assert.Empty(session.RecentProjects);
    }

    private static readonly TemplateInfo ExampleCatalog = new("Radio", "방송 대본 쓰기", ["라디오", "대화"],
        "라디오 방송", "대사로 진행", "일정 없음", "대화창");

    [Fact]
    public void ExternalTemplateCarriesItsOwnCatalogAndBinding()
    {
        string file = Manifest(classic);
        var json = JsonNode.Parse(File.ReadAllText(file))!;
        json["templateId"] = "ked-template-radio";
        File.WriteAllText(file, json.ToJsonString());
        Assert.Null(session.InstallTemplate(classic).Package);
        json["catalog"] = JsonSerializer.SerializeToNode(ExampleCatalog, PlayerTemplate.Json);
        File.WriteAllText(file, json.ToJsonString());
        var game = Install(classic);
        var row = CatalogTemplate.From(session.TemplateList()).Single(t => t.Id == "ked-template-radio");
        Assert.Equal("Radio", row.Info.Name);
        Assert.Equal(ExampleCatalog.Tags, row.Info.Tags);
        var read = session.CreateTemplateProject(game, temp.Root, "방송");
        Assert.NotNull(read.Project);
        Assert.Equal(row.Id, session.SelectedPlayer(read.Project).Binding!.TemplateId);
        Assert.Empty(starter.Started);
    }

    [Theory]
    [InlineData("ked-template-")]
    [InlineData("ked-template-../other")]
    [InlineData("ked-template-invalid/dir")]
    [InlineData("ked-template-radio.")]
    [InlineData("ked-template-Radio")]
    [InlineData("ked-template--radio")]
    [InlineData("unrelated")]
    public void CatalogIdsAreSinglePortableSegments(string id) => Assert.False(TemplateBinding.ValidId(id));

    [Theory]
    [InlineData("[]")]
    [InlineData("[null]")]
    [InlineData("[\"a\",\"A\"]")]
    [InlineData("[\"bad\\nlabel\"]")]
    [InlineData("[\"a\",\"b\",\"c\",\"d\",\"e\",\"f\"]")]
    public void CatalogRejectsInvalidMetadata(string tags)
    {
        string file = Manifest(classic);
        var json = JsonNode.Parse(File.ReadAllText(file))!;
        json["catalog"] = JsonSerializer.SerializeToNode(ExampleCatalog, PlayerTemplate.Json);
        json["catalog"]!["tags"] = JsonNode.Parse(tags);
        File.WriteAllText(file, json.ToJsonString());
        Assert.Null(session.InstallTemplate(classic).Package);
        Assert.Empty(session.TemplateList());
    }
}
