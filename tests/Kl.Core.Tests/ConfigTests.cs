namespace Kl.Core.Tests;

public sealed class ConfigTests
{
    [Fact]
    public void tools_json을_차례대로_읽는다()
    {
        ToolsFile tools = ToolsFile.Parse("""
            { "format": "ked-launcher-tools/1", "owner": "someone", "tools": ["b-tool", "a-tool"] }
            """);

        Assert.Equal("someone", tools.Owner);
        Assert.Equal(new[] { "b-tool", "a-tool" }, tools.Tools.ToArray());
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("""{ "format": "other/1", "owner": "o", "tools": [] }""")]
    [InlineData("""{ "format": "ked-launcher-tools/1", "tools": ["a"] }""")]
    [InlineData("""{ "format": "ked-launcher-tools/1", "owner": "o" }""")]
    [InlineData("""{ "format": "ked-launcher-tools/1", "owner": "o", "tools": ["../a"] }""")]
    [InlineData("""{ "format": "ked-launcher-tools/1", "owner": "o", "tools": ["a", "a"] }""")]
    [InlineData("""{ "format": "ked-launcher-tools/1", "owner": "o/p", "tools": ["a"] }""")]
    public void 쓸_수_없는_tools_json은_까닭과_함께_거절한다(string json)
    {
        Assert.Throws<LauncherConfigException>(() => ToolsFile.Parse(json));
    }

    [Fact]
    public void 저장소와_함께_나가는_tools_json을_읽는다()
    {
        ToolsFile tools = ToolsFile.Read(Path.Combine(RepoRoot(), "src", "Kl.App", "tools.json"));

        Assert.Equal(
            new[] { "ked-story-director", "ked-story-tools", "ked-motion-tool-characterRig" },
            tools.Tools.ToArray());
    }

    [Fact]
    public void 런처_자신의_release_json_바탕은_약속을_지킨다()
    {
        string json = File.ReadAllText(Path.Combine(RepoRoot(), "release.json"));

        ManifestRead read = ReleaseManifest.Parse(json, LauncherSession.SelfTool, new ToolVersion(0, 0, 0));

        Assert.Equal(ManifestProblem.None, read.Problem);
        ReleasePackage package = read.Manifest!.Packages[ToolInstaller.Platform];
        Assert.Equal("ked-launcher-v{version}-win-x64.zip", package.Asset);
        Assert.Equal("KedLauncher.exe", package.Run);
        Assert.Null(package.Sha256);
    }

    [Fact]
    public void 고른_판은_파일에_남고_없거나_깨진_파일은_빈_것이다()
    {
        using TempFolder temp = new();
        string path = Path.Combine(temp.Root, "state.json");

        LauncherState empty = LauncherState.Load(path);
        empty.Pick("a", new ToolVersion(0, 1, 0));
        empty.Pick("b", new ToolVersion(1, 0, 0));
        empty.Pick("b", null);
        LauncherState loaded = LauncherState.Load(path);

        File.WriteAllText(path, "{ broken");
        LauncherState broken = LauncherState.Load(path);

        Assert.Equal(new ToolVersion(0, 1, 0), loaded.Picked("a"));
        Assert.Null(loaded.Picked("b"));
        Assert.Null(broken.Picked("a"));
    }

    [Fact]
    public void 쓸_수_있는_폴더인지_본다()
    {
        using TempFolder temp = new();

        Assert.Null(new LauncherPaths(temp.Root).WriteProblem());
        Assert.NotNull(new LauncherPaths(Path.Combine(temp.Root, "missing", "deeper")).WriteProblem());
        Assert.Empty(Directory.GetFiles(temp.Root));
    }

    private static string RepoRoot()
    {
        for (DirectoryInfo? d = new(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            if (File.Exists(Path.Combine(d.FullName, "KedLauncher.sln")))
            {
                return d.FullName;
            }
        }

        throw new InvalidOperationException("저장소 루트를 찾지 못했다.");
    }
}
