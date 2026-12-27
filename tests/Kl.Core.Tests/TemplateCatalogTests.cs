using System.Text.Json;
using System.Text.Json.Nodes;

namespace Kl.Core.Tests;

public sealed partial class TemplateIntegrationTests
{
    private void RadioAssets()
    {
        foreach (var part in new[] { "Starter", "sample-project" })
        {
            var path = Path.Combine(classic, part, "game/template-assets.json");
            File.WriteAllText(path, File.ReadAllText(path).Replace("ked-template-classic", "ked-template-radio"));
        }
        InventoryV2(classic);
    }

    [Fact]
    public async Task ExtraBundleIsDiscoverableBeforeAddingAndAfterRemoving()
    {
        const string id = "ked-template-radio";
        var root = Path.Combine(paths.Root, "template-feed", id);
        var feed = Directory.CreateDirectory(Path.Combine(root, "v1.0.0")).FullName;
        var json = JsonNode.Parse(File.ReadAllText(Manifest(classic)))!;
        json["templateId"] = id;
        json["catalog"] = JsonSerializer.SerializeToNode(ExampleCatalog, ContractJson.Options);
        File.WriteAllText(Manifest(classic), json.ToJsonString());
        RadioAssets();
        File.WriteAllText(Path.Combine(root, "catalog.json"), json["catalog"]!.ToJsonString());
        string zip = Path.Combine(feed, $"{id}-v1.0.0.zip");
        System.IO.Compression.ZipFile.CreateFromDirectory(classic, zip);
        static string Digest(string file) => Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(file)));
        File.WriteAllText(Path.Combine(feed, "release.json"), Fake.Manifest(id, "1.0.0", sha256: Digest(zip)));
        File.WriteAllText(Path.Combine(feed, "ked-template.sha256"), Digest(Manifest(classic)));
        var row = session.TemplateCatalog().Single(t => t.Id == id);
        Assert.True(row.Available);
        Assert.Equal("Radio", row.Info.Name);
        Assert.Empty(session.TemplateList());
        var result = await session.AddTemplateAsync(id, default);
        Assert.Null(result.Problem);
        Assert.Single(session.TemplateCatalog().Single(t => t.Id == id).Versions);
        Assert.Null(session.RemoveTemplate(id, "1.0.0"));
        Assert.True(session.TemplateCatalog().Single(t => t.Id == id).Available);
        Assert.Empty(session.TemplateList());
    }

    [Theory]
    [InlineData("zip")]
    [InlineData("fingerprint")]
    [InlineData("version")]
    [InlineData("id")]
    [InlineData("cancel")]
    public async Task InvalidBundleDoesNotPublishTemplate(string failure)
    {
        string id = CatalogTemplate.Classic;
        string version = failure == "version" ? "1.1.0" : "1.0.0";
        string source = failure == "id" ? cycle : classic;
        string feed = Directory.CreateDirectory(Path.Combine(paths.Root, "template-feed", id, $"v{version}")).FullName;
        string zip = Path.Combine(feed, $"{id}-v{version}.zip");
        System.IO.Compression.ZipFile.CreateFromDirectory(source, zip);
        static string Hash(string path) => Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(path)));
        File.WriteAllText(Path.Combine(feed, "release.json"), Fake.Manifest(id, version,
            sha256: failure == "zip" ? new string('0', 64) : Hash(zip)));
        File.WriteAllText(Path.Combine(feed, "ked-template.sha256"),
            failure == "fingerprint" ? new string('0', 64) : Hash(Manifest(source)));
        var result = await session.AddTemplateAsync(id, new CancellationToken(failure == "cancel"));
        Assert.Null(result.Package);
        Assert.Contains(failure switch
        {
            "zip" => "ZIP", "fingerprint" => "지문", "version" => "버전", "id" => "Classic", _ => "취소"
        }, result.Problem);
        Assert.Empty(session.TemplateList());
        Assert.Empty(starter.Started);
    }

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
        json["catalog"] = JsonSerializer.SerializeToNode(ExampleCatalog, ContractJson.Options);
        File.WriteAllText(file, json.ToJsonString());
        RadioAssets();
        var game = Install(classic);
        var row = CatalogTemplate.From(session.TemplateList()).Single(t => t.Id == "ked-template-radio");
        Assert.Equal("Radio", row.Info.Name);
        Assert.Equal(ExampleCatalog.Tags, row.Info.Tags);
        var read = session.CreateTemplateProject(game, temp.Root, "방송");
        Assert.NotNull(read.Project);
        Assert.Equal(row.Id, session.SelectedPlayer(read.Project).Binding!.TemplateId);
        Assert.Empty(starter.Started);
    }

    [Fact]
    public void ScreenshotMustBeDeclaredAndStaysInTemplate()
    {
        var shot = new CatalogScreenshot("타이틀", "Editor/screenshots/title.png");
        var json = JsonNode.Parse(File.ReadAllText(Manifest(classic)))!;
        json["catalog"] = JsonSerializer.SerializeToNode(ExampleCatalog with { Screenshots = [shot] }, ContractJson.Options);
        File.WriteAllText(Manifest(classic), json.ToJsonString());
        Assert.Null(session.InstallTemplate(classic).Package);

        byte[] bytes = [1, 2, 3];
        Directory.CreateDirectory(Path.Combine(classic, "Editor/screenshots"));
        File.WriteAllBytes(Path.Combine(classic, shot.Path), bytes);
        var hash = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(bytes));
        json["files"]!.AsArray().Add(JsonSerializer.SerializeToNode(new TemplateFile(shot.Path, hash), ContractJson.Options));
        File.WriteAllText(Manifest(classic), json.ToJsonString());
        var game = Install(classic);
        using var input = session.OpenScreenshot(game, shot);
        Assert.Equal(bytes.Length, input.Length);
        Assert.Throws<InvalidDataException>(() => session.OpenScreenshot(game, shot with { Path = "../title.png" }));
        var project = session.CreateTemplateProject(game, temp.Root, "방송").Project!;
        Assert.False(File.Exists(Path.Combine(project.Folder, shot.Path)));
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
        json["catalog"] = JsonSerializer.SerializeToNode(ExampleCatalog, ContractJson.Options);
        json["catalog"]!["tags"] = JsonNode.Parse(tags);
        File.WriteAllText(file, json.ToJsonString());
        Assert.Null(session.InstallTemplate(classic).Package);
        Assert.Empty(session.TemplateList());
    }
}
