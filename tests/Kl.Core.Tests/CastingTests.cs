namespace Kl.Core.Tests;

public sealed class CastingTests : IDisposable
{
    private const string Manifest = """
        {"speakers":[{"name":"하린","characterId":"harin"},{"name":"시구레","characterId":"sigure"}],
         "chapters":[{"chapterId":"ch01","episodes":[{"sceneId":"학교 앞"},{"sceneId":"학교 앞"}]}]}
        """;
    private const string Scene = "ch01_학교_앞.yarn";
    private const string Dialogue = "title: Day\n---\n// 하린: 설명 #line:fake\n하린: 안녕 #line:ln_1\n하린: 반가워 #line:ln_2\n시구레: 응 #line:ln_3\n===\n";
    private const string Face = "assets/portraits/leaf/a/02.png";
    private readonly TempFolder _temp = new();
    private readonly string _project;
    private readonly string _folder;
    private readonly string _game;
    private readonly LauncherSession _session;
    private readonly LauncherPaths _paths;

    public CastingTests()
    {
        _paths = new(_temp.Sub("launcher"));
        _session = new(_paths, new ToolsFile("fake", [Fake.Tool]), new FolderReleaseSource(_temp.Sub("feed")), new FakeStarter(), new(0, 5, 0));
        _project = FakeProject.Make(_temp.Root);
        _folder = FakeProject.AddStory(_project, "festival", game: true);
        Put(_folder, "festival.vnproject.json", Manifest);
        Put(_folder, "exported/yarn/" + Scene, Dialogue);
        _game = Path.Combine(_project, "game/story/festival");
        Put(_game, Scene, Dialogue);
        Put(_project, "assets/backgrounds/night.png", "png");
        Put(_project, "assets/audio/jazz.wav", "wav");
        var other = FakeProject.Make(_temp.Root, "source");
        Put(other, Face, "png");
        Put(other, "assets/portraits/leaf/character.json", "{}");
        Assert.Null(_session.StoreContent(other, new("assets/portraits/leaf")).Problem);
    }

    public void Dispose() => _temp.Dispose();

    private static void Put(string root, string file, string text)
    {
        string path = Path.Combine(root, file);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    private CastingPlan Plan() => _session.LoadCasting(_project, "festival").Plan!;
    private static Dictionary<string, CastingOption> Pick(CastingPlan plan) =>
        plan.Fields.ToDictionary(f => f.Key, f => plan.Options.First(o => o.Kind == f.Kind));

    private static void Compose(string stage)
    {
        string game = Path.GetFullPath(Path.Combine(stage, "../../../game/story/festival"));
        Put(game, Scene, File.ReadAllText(Path.Combine(stage, Scene)));
        Put(stage, ".composed.json", """{"files":{}}""");
    }

    [Fact]
    public void 창고의_같은_인물을_한번만_꺼내고_원고와_대사는_유지한다()
    {
        var plan = Plan();
        Assert.Equal(4, plan.Fields.Count);
        Assert.Equal(3, plan.Options.Count);
        var result = _session.SaveCasting(plan, Pick(plan), false);
        Assert.Null(result.Problem);
        Assert.Equal(1, result.Copied);
        Assert.True(File.Exists(Path.Combine(_project, Face)));
        Assert.True(File.Exists(Path.Combine(_project, "assets/portraits/leaf/character.json")));
        Assert.Equal(Face, Plan().Saved["speaker/하린"]);
        Assert.Equal(Manifest, File.ReadAllText(Path.Combine(_folder, "festival.vnproject.json")));
        Assert.False(Directory.Exists(Path.Combine(_folder, "staging")));
        Assert.Equal(Dialogue, File.ReadAllText(Path.Combine(_game, Scene)));
        Assert.NotNull(_session.SaveCasting(plan, Pick(plan), false).Problem);
    }

    [Fact]
    public void 초안은_화자가_바뀌는_줄과_장면_첫줄에만_쓴다()
    {
        Put(_project, "assets/portraits/snow/b/03.png", "png");
        var plan = Plan();
        var picks = Pick(plan);
        picks["speaker/하린"] = plan.Options.Single(o => o.Path == Face);
        var result = _session.WriteCasting(plan, picks, Compose);
        Assert.Null(result.Problem);
        string text = File.ReadAllText(Path.Combine(_game, Scene));
        Assert.Contains("<<at start bg_spawn bg_main night>>", text);
        Assert.Contains("<<at start bgm audio/jazz 0.5s>>", text);
        Assert.Contains("cast s1 snow b 03", text);
        Assert.Single(text.Split('\n'), line => line.Contains("cast s1 leaf a 02"));
        Assert.Equal(Dialogue, string.Join("\n", text.Split('\n').Where(line => !line.StartsWith("<<"))));
        Assert.Equal(text, File.ReadAllText(Path.Combine(_folder, "staging", Scene)));
        Assert.Equal(Dialogue, File.ReadAllText(Path.Combine(_folder, "exported/yarn", Scene)));
        plan = Plan();
        Assert.Null(_session.WriteCasting(plan, new Dictionary<string, CastingOption>(), Compose).Problem);
        Assert.Equal(Dialogue, File.ReadAllText(Path.Combine(_game, Scene)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void 수동으로_고친_연출과_게임_파일을_덮지_않는다(bool staging)
    {
        var plan = Plan();
        Assert.Null(_session.WriteCasting(plan, Pick(plan), Compose).Problem);
        string folder = staging ? Path.Combine(_folder, "staging") : _game;
        Put(folder, Scene, "수동 편집");
        var next = Plan();
        Assert.NotNull(_session.WriteCasting(next, new Dictionary<string, CastingOption>(), Compose).Problem);
        Assert.Equal("수동 편집", File.ReadAllText(Path.Combine(folder, Scene)));
        Assert.Equal(4, Plan().Saved.Count);
    }

    [Fact]
    public void 합성이_실패하면_패키지와_배정표와_출력을_모두_보류한다()
    {
        var plan = Plan();
        var result = _session.WriteCasting(plan, Pick(plan), _ => throw new IOException("중단"));
        Assert.Equal("중단", result.Problem);
        Assert.False(File.Exists(Path.Combine(_project, Face)));
        Assert.False(File.Exists(Path.Combine(_folder, "casting.json")));
        Assert.Equal(Dialogue, File.ReadAllText(Path.Combine(_game, Scene)));
        Assert.Empty(Directory.EnumerateDirectories(_project, ".ked-cast-*"));
    }

    [Fact]
    public void 오래된_목록과_누락된_재료와_잘못된_명령_인자를_거부한다()
    {
        Put(_project, "assets/backgrounds/잘못된 이름.png", "png");
        var plan = Plan();
        Assert.Single(plan.Warnings);
        var picks = Pick(plan);
        File.Delete(Path.Combine(_project, "assets/backgrounds/night.png"));
        Assert.NotNull(_session.SaveCasting(plan, picks, false).Problem);
        picks["speaker/하린"] = new(CastingKind.Portrait, "../escape", "bad");
        Assert.NotNull(_session.SaveCasting(plan, picks, false).Problem);
        Put(_folder, "festival.vnproject.json", Manifest + " ");
        Assert.NotNull(_session.SaveCasting(plan, Pick(plan), false).Problem);
        Assert.False(File.Exists(Path.Combine(_project, Face)));
    }

    [Fact]
    public void 마지막_교체에_실패하면_먼저_옮긴_재료와_파일을_복원한다()
    {
        using var batch = new CastingBatch(_project);
        Put(batch.Root, "one", "new");
        Put(batch.Root, "two", "new");
        string target = Path.Combine(_game, Scene);
        batch.Add(Path.Combine(batch.Root, "one"), target, CastingBatch.Fingerprint(target));
        string added = Path.Combine(_game, "added");
        batch.Add(Path.Combine(batch.Root, "two"), added);
        batch.Add(Path.Combine(batch.Root, "absent"), Path.Combine(_game, "failed"));
        Assert.ThrowsAny<IOException>(batch.Commit);
        Assert.Equal(Dialogue, File.ReadAllText(target));
        Assert.False(File.Exists(added));
    }

    [Fact]
    public void 수동으로_초안을_모두_지운_장면도_보호한다()
    {
        var plan = Plan();
        Assert.Null(_session.WriteCasting(plan, Pick(plan), Compose).Problem);
        Put(_folder, "staging/" + Scene, Dialogue);
        var second = Plan();
        Assert.NotNull(_session.WriteCasting(second, Pick(second), Compose).Problem);
        Assert.Equal(Dialogue, File.ReadAllText(Path.Combine(_folder, "staging", Scene)));
    }

    [Fact]
    public void 분기에서_첫_배경을_누락할_수_있으면_적용하지_않는다()
    {
        string dialogue = "title: Day\n---\n<<if $a>>\n  하린: 안녕 #line:ln_1\n<<endif>>\n===\n";
        var plan = Plan();
        Put(_folder, "exported/yarn/" + Scene, dialogue);
        var result = _session.WriteCasting(plan, Pick(plan), Compose);
        Assert.Contains("조건문", result.Problem);
        Assert.False(File.Exists(Path.Combine(_project, Face)));
    }

    [Fact]
    public void 손상된_배정표를_초기화하지_않는다()
    {
        Put(_folder, "casting.json", "{broken");
        Assert.NotNull(_session.LoadCasting(_project, "festival").Problem);
        Assert.Equal("{broken", File.ReadAllText(Path.Combine(_folder, "casting.json")));
    }
}
