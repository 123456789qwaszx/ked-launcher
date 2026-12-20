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

    [Fact]
    public void 안내와_툴마다의_설명서는_없어도_되고_있으면_https_주소다()
    {
        ToolsFile plain = ToolsFile.Parse("""
            { "format": "ked-launcher-tools/1", "owner": "o", "tools": ["a"] }
            """);

        Assert.Null(plain.Guide);
        Assert.Null(plain.GuideOf("a"));

        ToolsFile guided = ToolsFile.Parse("""
            { "format": "ked-launcher-tools/1", "owner": "o", "tools": ["a", "b"],
              "guide": "https://example.com/start", "guides": { "b": "https://example.com/b" } }
            """);

        Assert.Equal("https://example.com/start", guided.Guide);
        Assert.Null(guided.GuideOf("a"));
        Assert.Equal("https://example.com/b", guided.GuideOf("b"));
    }

    [Fact]
    public void 자리를_적을_실행_파일과_일을_맡은_툴은_없어도_되고_있으면_tools의_툴이다()
    {
        ToolsFile plain = ToolsFile.Parse("""
            { "format": "ked-launcher-tools/1", "owner": "o", "tools": ["a"] }
            """);

        Assert.Empty(plain.Programs!);
        Assert.Null(plain.ToolOf(ToolsFile.PlayerRole));

        ToolsFile full = ToolsFile.Parse("""
            { "format": "ked-launcher-tools/1", "owner": "o", "tools": ["a", "b"],
              "roles": { "player": "b", "writer": "a", "someday": "a" },
              "programs": { "player": { "tool": "b", "file": "Player.exe" }, "cli": { "tool": "a", "file": "bin/cli.exe" } } }
            """);

        Assert.Equal("b", full.ToolOf(ToolsFile.PlayerRole));
        Assert.Equal("a", full.ToolOf(ToolsFile.WriterRole));
        Assert.Null(full.ToolOf(ToolsFile.StagerRole));
        Assert.Equal(new ProgramFile("b", "Player.exe"), full.Programs!["player"]);
        Assert.Equal(new ProgramFile("a", "bin/cli.exe"), full.Programs["cli"]);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("""{ "format": "other/1", "owner": "o", "tools": [] }""")]
    [InlineData("""{ "format": "ked-launcher-tools/1", "tools": ["a"] }""")]
    [InlineData("""{ "format": "ked-launcher-tools/1", "owner": "o" }""")]
    [InlineData("""{ "format": "ked-launcher-tools/1", "owner": "o", "tools": ["../a"] }""")]
    [InlineData("""{ "format": "ked-launcher-tools/1", "owner": "o", "tools": ["a", "a"] }""")]
    [InlineData("""{ "format": "ked-launcher-tools/1", "owner": "o/p", "tools": ["a"] }""")]
    [InlineData("""{ "format": "ked-launcher-tools/1", "owner": "o", "tools": ["a"], "guide": "http://example.com" }""")]
    [InlineData("""{ "format": "ked-launcher-tools/1", "owner": "o", "tools": ["a"], "guide": "docs/GUIDE.md" }""")]
    [InlineData("""{ "format": "ked-launcher-tools/1", "owner": "o", "tools": ["a"], "guides": ["https://example.com"] }""")]
    [InlineData("""{ "format": "ked-launcher-tools/1", "owner": "o", "tools": ["a"], "guides": { "b": "https://example.com" } }""")]
    [InlineData("""{ "format": "ked-launcher-tools/1", "owner": "o", "tools": ["a"], "guides": { "a": 3 } }""")]
    [InlineData("""{ "format": "ked-launcher-tools/1", "owner": "o", "tools": ["a"], "roles": ["a"] }""")]
    [InlineData("""{ "format": "ked-launcher-tools/1", "owner": "o", "tools": ["a"], "roles": { "player": "b" } }""")]
    [InlineData("""{ "format": "ked-launcher-tools/1", "owner": "o", "tools": ["a"], "programs": { "p": { "tool": "b", "file": "p.exe" } } }""")]
    [InlineData("""{ "format": "ked-launcher-tools/1", "owner": "o", "tools": ["a"], "programs": { "p": { "tool": "a" } } }""")]
    [InlineData("""{ "format": "ked-launcher-tools/1", "owner": "o", "tools": ["a"], "programs": { "p": { "tool": "a", "file": "../p.exe" } } }""")]
    [InlineData("""{ "format": "ked-launcher-tools/1", "owner": "o", "tools": ["a"], "programs": { "p": { "tool": "a", "file": "C:/p.exe" } } }""")]
    [InlineData("""{ "format": "ked-launcher-tools/1", "owner": "o", "tools": ["a"], "programs": { "../p": { "tool": "a", "file": "p.exe" } } }""")]
    [InlineData("""{ "format": "ked-launcher-tools/1", "owner": "o", "tools": ["a"], "programs": { "p.txt": { "tool": "a", "file": "p.exe" } } }""")]
    public void 쓸_수_없는_tools_json은_까닭과_함께_거절한다(string json)
    {
        Assert.Throws<LauncherConfigException>(() => ToolsFile.Parse(json));
    }

    [Fact]
    public void 이전_설정의_도구와_남은_참조를_제외하되_현행_설정은_검증한다()
    {
        const string json = """
            { "format": "ked-launcher-tools/1", "owner": "o", "tools": ["editor", "ked-motion-tool-characterRig"],
              "roles": { "writer": "editor", "rigger": "ked-motion-tool-characterRig", "old": "ked-motion-tool-characterRig" },
              "programs": { "st": {"tool":"editor","file":"st.exe"}, "rigger": {"tool":"ked-motion-tool-characterRig","file":"Mt.App.exe"} },
              "guides": { "ked-motion-tool-characterRig": "https://example.com/old", "editor": "https://example.com/editor" } }
            """;
        foreach (var input in new[] { json, json.Replace(", \"ked-motion-tool-characterRig\"],", "],") })
        {
            var tools = ToolsFile.Parse(input);
            Assert.Equal("editor", Assert.Single(tools.Tools));
            Assert.Equal("writer", Assert.Single(tools.Roles!).Key);
            Assert.Equal("st", Assert.Single(tools.Programs!).Key);
            Assert.Equal("editor", Assert.Single(tools.Guides!).Key);
        }
        Assert.Throws<LauncherConfigException>(() => ToolsFile.Parse(json.Replace("st.exe", "../st.exe")));
    }

    [Fact]
    public void 별칭으로_등록한_이전_도구는_다른_역할이_함께_쓰는_경우에만_유지한다()
    {
        const string data = """
            { "format":"ked-launcher-tools/1", "owner":"local", "tools":["old","writer"],
              "roles":{"writer":"writer","rigger":"old"},
              "programs":{"rigger":{"tool":"old","file":"editor.exe"}},
              "guides":{"old":"https://example.com/manual"} }
            """;
        var current = ToolsFile.Parse(data);
        Assert.Equal("writer", Assert.Single(current.Tools));
        Assert.Empty(current.Guides!);
        Assert.Empty(current.Programs!);
        Assert.Null(current.ToolOf("rigger"));

        var shared = ToolsFile.Parse(data.Replace("\"writer\":\"writer\"", "\"writer\":\"old\""));
        Assert.Contains("old", shared.Tools);
        Assert.Equal("old", shared.ToolOf("writer"));
        Assert.Null(shared.ToolOf("rigger"));
        Assert.Empty(shared.Programs!);
    }

    [Fact]
    public void 저장소와_함께_나가는_tools_json을_읽는다()
    {
        ToolsFile tools = ToolsFile.Read(Path.Combine(RepoRoot(), "src", "Kl.App", "tools.json"));

        string[] authoring = ["ked-story-director", "ked-story-tools"];
        const string player = "ked-presentation-runtime";
        const string assets = "ked-story-assets";

        // 일이 흐르는 차례(작가 → 연출가 → 플레이어), 그 곁에 재료(넷째 — 프로젝트 머리의 「재료」).
        Assert.Equal(authoring.Append(player).Append(assets).ToArray(), tools.Tools.ToArray());

        // 처음 쓰는 사람의 안내 · 툴마다의 설명서 — 런처 저장소의 docs/GUIDE.md와 각 저장소의 설명서(main). 플레이어의 쓰는 법은 안내서가 맡는다.
        Assert.Equal("https://github.com/123456789qwaszx/ked-launcher/blob/main/docs/GUIDE.md", tools.Guide);
        Assert.True(File.Exists(Path.Combine(RepoRoot(), "docs", "GUIDE.md")));
        Assert.All(authoring, tool => Assert.StartsWith($"https://github.com/123456789qwaszx/{tool}/blob/main/docs/", tools.GuideOf(tool)));
        Assert.Equal($"https://github.com/123456789qwaszx/{assets}/blob/main/README.md", tools.GuideOf(assets));
        Assert.Null(tools.GuideOf(player));

        // 프로젝트의 단추가 여는 툴 — 넷 모두 적혀 있다.
        Assert.Equal(authoring[0], tools.ToolOf(ToolsFile.WriterRole));
        Assert.Equal(authoring[1], tools.ToolOf(ToolsFile.StagerRole));
        Assert.Null(tools.ToolOf(ToolsFile.RiggerRole));
        Assert.Equal(player, tools.ToolOf(ToolsFile.PlayerRole));
        Assert.Equal(assets, tools.ToolOf(ToolsFile.AssetsRole));

        // 자리를 적어 주는 실행 파일 — 이름은 툴이 읽는 자리 파일의 이름이다(player.txt · st.txt — 런타임 docs/PLAN_player.md §5.5).
        Assert.Equal(new ProgramFile(player, "KedPlayer.exe"), tools.Programs!["player"]);
        Assert.Equal(new ProgramFile(authoring[1], "st.exe"), tools.Programs["st"]);
        Assert.DoesNotContain("rigger", tools.Programs.Keys);
        Assert.Equal(2, tools.Programs.Count);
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
    public void 옛_런처가_쓴_state_json도_읽고_새_칸은_기본값이다_꼴의_이름은_그대로다()
    {
        using TempFolder temp = new();
        string path = Path.Combine(temp.Root, "state.json");
        string project = Path.Combine(temp.Root, "작품");

        // v0.2의 파일 — opened 칸이 없다.
        File.WriteAllText(path, $$"""
            { "format": "ked-launcher-state/1", "picked": { "a": "0.1.0" }, "projects": [ {{System.Text.Json.JsonSerializer.Serialize(project)}} ] }
            """);

        LauncherState old = LauncherState.Load(path);
        Assert.Equal(new[] { project }, old.Projects.ToArray());
        Assert.Null(old.Opened(project));
        Assert.Equal(new ToolVersion(0, 1, 0), old.Picked("a"));

        DateTimeOffset when = new(2026, 12, 11, 21, 40, 0, TimeSpan.FromHours(9));
        old.TouchProject(project, when);

        string written = File.ReadAllText(path);
        Assert.Contains("\"format\": \"ked-launcher-state/1\"", written);
        Assert.Equal(when, LauncherState.Load(path).Opened(project));
    }

    [Fact]
    public void 창의_자리와_크기를_기억하고_깨진_값은_버린다()
    {
        using TempFolder temp = new();
        string path = Path.Combine(temp.Root, "state.json");

        LauncherState state = LauncherState.Load(path);
        Assert.Null(state.Window);

        state.RememberWindow(new WindowPlacement(-1200, 80, 1180.4, 760, Maximized: true));
        Assert.Equal(new WindowPlacement(-1200, 80, 1180, 760, true), LauncherState.Load(path).Window);

        // 너무 작은 창 · 숫자가 아닌 값은 기억하지 않는다.
        state.RememberWindow(new WindowPlacement(0, 0, 40, 40, false));
        Assert.Equal(1180, LauncherState.Load(path).Window!.Width);

        File.WriteAllText(path, """{ "format": "ked-launcher-state/1", "picked": {}, "window": { "x": 0, "y": 0, "width": "넓게", "height": 700 } }""");
        Assert.Null(LauncherState.Load(path).Window);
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
