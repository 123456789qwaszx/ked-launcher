namespace Kl.Core.Tests;

public sealed class BasicMaterialTests
{
    private static readonly byte[] Png = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=");

    private static LauncherSession Launcher(TempFolder temp) => new(new LauncherPaths(temp.Sub("launcher")),
        new ToolsFile("fake", [Fake.Tool]), new FolderReleaseSource(temp.Sub("source")), new FakeStarter(), new(0, 8, 2));

    [Fact]
    public void OnlyDeclaredAllowedFilesCanBeIncluded()
    {
        using TempFolder temp = new();
        var root = temp.Sub("materials");
        foreach (string directory in new[] { "emojis", "cutin-panels", "popups", "portraits" })
        {
            var path = Directory.CreateDirectory(Path.Combine(root, directory)).FullName;
            File.WriteAllBytes(Path.Combine(path, "test.png"), Png);
            File.WriteAllBytes(Path.Combine(path, "other.png"), Png);
        }
        File.WriteAllText(Path.Combine(root, "catalog.json"), """
            [
              {"category":"감정표현","file":"emojis/test.png","name":"웃음","set":"감정"},
              {"category":"화면 효과","file":"cutin-panels/test.png","name":"컷인"},
              {"category":"화면 효과","file":"popups/test.png","name":"팝업"},
              {"category":"캐릭터","file":"portraits/test.png","name":"인물"},
              {"category":"배경","file":"../test.png","name":"다른 경로"},
              {"category":"감정표현","file":"emojis/test.png","name":"중복"},
              {"category":"감정표현","file":"emojis/gone.png","name":"누락"}
            ]
            """);
        var catalog = BasicMaterial.ReadCatalog(root);
        Assert.Equal(4, catalog.Problems.Count);
        Assert.Equal(new[] { "이모지", "컷인", "팝업" }, catalog.Items.Select(i => i.File.Kind));
        var session = Launcher(temp);
        var target = session.OpenProject(FakeProject.Make(temp.Root)).Project!;
        var result = session.AddBasicMaterials(target, catalog.Items);
        Assert.Null(result.Problem);
        Assert.Equal(3, result.Added);
        foreach (var item in catalog.Items)
            Assert.True(File.Exists(Path.Combine(target.Folder, item.File.Unit().Target)));
        Assert.Empty(session.LibraryContents().Items);
    }

    [Fact]
    public void ChangedSourceOrProjectDoesNotLeaveHalfASet()
    {
        using TempFolder temp = new();
        var root = temp.Sub("materials");
        var images = Directory.CreateDirectory(Path.Combine(root, "emojis")).FullName;
        File.WriteAllText(Path.Combine(root, "catalog.json"), """
            [
              {"category":"감정표현","file":"emojis/up.png","name":"기쁨","set":"기본"},
              {"category":"감정표현","file":"emojis/down.png","name":"슬픔","set":"기본"}
            ]
            """);
        File.WriteAllBytes(Path.Combine(images, "up.png"), Png);
        var second = Path.Combine(images, "down.png");
        File.WriteAllBytes(second, Png);
        var set = BasicMaterial.ReadCatalog(root).Items;
        Assert.Equal(2, set.Count);
        var session = Launcher(temp);
        var target = session.OpenProject(FakeProject.Make(temp.Root)).Project!;
        File.WriteAllBytes(second, [.. Png, 0]);
        Assert.NotNull(session.AddBasicMaterials(target, set).Problem);
        Assert.False(File.Exists(Path.Combine(target.Folder, "assets", "emojis", "up.png")));
        Assert.False(File.Exists(Path.Combine(target.Folder, "ked-sources.json")));
        File.WriteAllBytes(second, Png);
        FakeProject.Make(temp.Root);
        Assert.NotNull(session.AddBasicMaterials(target, set).Problem);
        Assert.False(File.Exists(Path.Combine(target.Folder, "assets", "emojis", "up.png")));
    }
}
