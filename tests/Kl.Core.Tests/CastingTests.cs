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
        File.Delete(Path.Combine(_project, "game/script/festival.yarn"));
        Put(_folder, "project.vnproject.json", Manifest);
        Put(_folder, "exported/yarn/" + Scene, Dialogue);
        _game = Path.Combine(_project, "game/script");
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
        if (text is "png" or "wav")
            File.WriteAllBytes(path, Convert.FromBase64String(text == "png"
                ? "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII="
                : "UklGRiYAAABXQVZFZm10IBAAAAABAAEAQB8AAIA+AAACABAAZGF0YQIAAAAAAA=="));
        else File.WriteAllText(path, text);
    }

    private CastingPlan Plan() => _session.LoadCasting(_project).Plan!;

    [Fact]
    public void NestedLibraryKeysComposeWithBundledTools()
    {
        Put(_game, "festival.progression.json", """
            {"ChapterId":"festival","StartEpisodeId":"e","Nodes":[{"EpisodeId":"e","DialogueEntryId":"Day","NextOptions":[]}]}
            """);
        string receipt = Path.Combine(_folder, "exported/.delivered.json");
        File.WriteAllText(receipt, System.Text.Json.JsonSerializer.Serialize(new
        {
            files = new[] { new { name = Scene, format = "DialogueYarn", folder = "../../game/script",
                sha256 = CastingBatch.Fingerprint(Path.Combine(_game, Scene)) } }
        }));
        var source = FakeProject.Make(_temp.Root, "nested");
        foreach (var path in new[] { "assets/backgrounds/School/Room.PNG", "assets/backgrounds/Night/Room.png", "assets/audio/효과/Bell.WAV" })
        {
            Put(source, path, path.EndsWith(".WAV") ? "wav" : "png");
            Assert.Null(_session.StoreContent(source, new(path)).Problem);
        }
        Put(_project, "assets/portraits/Mina/a/1.png", "png");
        var plan = Plan();
        var picks = plan.Fields.ToDictionary(f => f.Key, f => plan.Options.Single(o => o.Label == (f.Kind switch
        {
            CastingKind.Background => "school/room",
            CastingKind.Music => "효과/bell",
            _ => "mina  /  a  /  01"
        })));
        var result = _session.SaveCasting(plan, picks, true);
        Assert.Null(result.Problem);
        Assert.Equal(2, result.Copied);
        var text = File.ReadAllText(Path.Combine(_game, Scene));
        Assert.Contains("bg_spawn bg_main school/room", text);
        Assert.Contains("bgm 효과/bell 0.5s", text);
        Assert.Contains("cast s1 mina a 01", text);
        Assert.Equal("assets/backgrounds/School/Room.PNG", Plan().Saved["background/" + Scene]);
        Assert.False(File.Exists(Path.Combine(_project, "assets/backgrounds/Night/Room.png")));
        CastingDraft.Compose(Path.Combine(_folder, "staging"));
        var next = Plan();
        Assert.Null(_session.SaveCasting(next, next.Fields.ToDictionary(f => f.Key,
            f => next.Options.Single(o => o.Package == null && o.Path == picks[f.Key].Path)), true).Problem);
    }

    [Fact]
    public void SameFolderWithNewProjectIdRejectsOldCastingPlan()
    {
        var old = Plan();
        var file = Path.Combine(_project, KedProject.FileName);
        var current = KedProject.Read(_project).Project!.Manifest;
        File.WriteAllBytes(file, (current with { ProjectId = Guid.NewGuid().ToString("N") }).Bytes());
        Assert.NotEqual(old.Revision, Plan().Revision);
        Assert.NotNull(_session.SaveCasting(old, Pick(old), false).Problem);
        Assert.False(File.Exists(Path.Combine(_folder, "casting.json")));
    }
    private static Dictionary<string, CastingOption> Pick(CastingPlan plan) =>
        plan.Fields.ToDictionary(f => f.Key, f => plan.Options.First(o => o.Kind == f.Kind));

    private static void Compose(string stage)
    {
        string game = Path.GetFullPath(Path.Combine(stage, "../../game/script"));
        Put(game, Scene, Ked.Presentation.Core.KedScript.Compile(File.ReadAllText(Path.Combine(stage, Scene))));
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
        Assert.Equal(Manifest, File.ReadAllText(Path.Combine(_folder, "project.vnproject.json")));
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
        Assert.Contains("<<at start bgm jazz 0.5s>>", text);
        Assert.Contains("cast s1 snow b 03", text);
        Assert.Single(text.Split('\n'), line => line.Contains("cast s1 leaf a 02"));
        Assert.Equal(Dialogue, string.Join("\n", text.Split('\n').Where(line => !line.StartsWith("<<"))));
        string draft = File.ReadAllText(Path.Combine(_folder, "staging", Scene));
        Assert.Contains("@start\n    bg_main.spawn night", draft);
        Assert.Contains("s1.cast snow b 03", draft);
        Assert.Contains("s1.fade 100% 0fr", draft);
        Assert.Equal(text, Ked.Presentation.Core.KedScript.Compile(draft));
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
        if (Directory.Exists(Path.Combine(_project, ".ked"))) Assert.Empty(Directory.EnumerateDirectories(Path.Combine(_project, ".ked")));
    }

    [Fact]
    public void 오래된_목록과_누락된_재료와_잘못된_명령_인자를_거부한다()
    {
        Put(_project, "assets/backgrounds/잘못된 이름.png", "png");
        var plan = Plan();
        Assert.Single(plan.Warnings);
        Assert.DoesNotContain(plan.Options, o => o.Kind == CastingKind.Background);
        File.Delete(Path.Combine(_project, "assets/backgrounds/잘못된 이름.png"));
        plan = Plan();
        var picks = Pick(plan);
        File.Delete(Path.Combine(_project, "assets/backgrounds/night.png"));
        Assert.NotNull(_session.SaveCasting(plan, picks, false).Problem);
        picks["speaker/하린"] = new(CastingKind.Portrait, "../escape", "bad");
        Assert.NotNull(_session.SaveCasting(plan, picks, false).Problem);
        Put(_folder, "project.vnproject.json", Manifest + " ");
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
        Assert.NotNull(_session.LoadCasting(_project).Problem);
        Assert.Equal("{broken", File.ReadAllText(Path.Combine(_folder, "casting.json")));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void 원고_자동_갱신만_재현해서_인계한다(bool handEdited)
    {
        void Refresh(string stage)
        {
            Compose(stage);
            if (File.ReadAllText(Path.Combine(stage, "../exported/yarn", Scene)).Contains("잘 지내"))
            {
                string game = Path.GetFullPath(Path.Combine(stage, "../../game/script"));
                Put(game, Scene, File.ReadAllText(Path.Combine(game, Scene)).Replace("안녕", "잘 지내"));
                Put(stage, ".composed.json", """{"files":{"updated":true}}""");
            }
        }
        var plan = Plan();
        Assert.Null(_session.WriteCasting(plan, Pick(plan), Refresh).Problem);
        Put(_folder, "exported/yarn/" + Scene, Dialogue.Replace("안녕", "잘 지내"));
        Refresh(Path.Combine(_folder, "staging"));
        string file = Path.Combine(_game, Scene);
        if (handEdited)
        {
            string original = File.ReadAllText(file);
            Assert.Contains("0fr>>", original);
            File.WriteAllText(file, original.Replace("0fr>>", "12fr>>"));
        }
        string old = File.ReadAllText(file);
        var next = Plan();
        var selections = Pick(next);
        selections.Remove("music/" + Scene);
        var result = _session.WriteCasting(next, selections, Refresh);
        if (handEdited)
        {
            Assert.NotNull(result.Problem);
            Assert.Equal(old, File.ReadAllText(file));
            return;
        }
        Assert.Null(result.Problem);
        Assert.Contains("잘 지내", File.ReadAllText(file));
        Assert.DoesNotContain("bgm", File.ReadAllText(file));
    }

    [Fact]
    public void 이름을_맞바꿔도_고유한_캐릭터_키로_복원한다()
    {
        Put(_project, "assets/portraits/snow/b/03.png", "png");
        var plan = Plan();
        var picks = Pick(plan);
        picks["speaker/하린"] = plan.Options.Single(o => o.Path == Face);
        Assert.Null(_session.SaveCasting(plan, picks, false).Problem);
        Put(_folder, "project.vnproject.json", Manifest.Replace("하린", "임시").Replace("시구레", "하린").Replace("임시", "시구레"));
        var next = Plan();
        Assert.False(next.NeedsReview);
        Assert.Equal(Face, next.Saved["speaker/시구레"]);
        Assert.NotEqual(Face, next.Saved["speaker/하린"]);
        Assert.Equal(2, next.Warnings.Count);
    }

    [Fact]
    public void 키가_겹치면_확인없이_배정을_버리지_않는다()
    {
        var plan = Plan();
        Assert.Null(_session.SaveCasting(plan, Pick(plan), false).Problem);
        Put(_folder, "project.vnproject.json", Manifest.Replace("sigure", "harin"));
        var next = Plan();
        Assert.True(next.NeedsReview);
        Assert.DoesNotContain("speaker/하린", next.Saved.Keys);
        Assert.NotNull(_session.SaveCasting(next, Pick(next), false).Problem);
        Assert.Null(_session.SaveCasting(next, Pick(next), false, confirmReview: true).Problem);
    }

    [Fact]
    public void 배정만_저장과_초안_적용과_외부_편집을_구분한다()
    {
        var plan = Plan();
        Assert.Equal(DraftState.None, plan.State);
        Assert.Null(_session.WriteCasting(plan, Pick(plan), Compose).Problem);
        var next = Plan();
        Assert.Equal(DraftState.Applied, next.State);
        var picks = Pick(next);
        picks.Remove("music/" + Scene);
        Assert.Null(_session.SaveCasting(next, picks, false).Problem);
        Assert.Equal(DraftState.Pending, Plan().State);
        Assert.Contains("bgm", File.ReadAllText(Path.Combine(_game, Scene)));
        Assert.Null(_session.WriteCasting(Plan(), picks, Compose).Problem);
        Assert.Equal(DraftState.Applied, Plan().State);
        Put(_game, Scene, "직접 수정");
        Assert.Equal(DraftState.Changed, Plan().State);
    }

    [Theory]
    [InlineData("assets/backgrounds/night.png")]
    [InlineData("assets/audio/jazz.wav")]
    [InlineData(Face)]
    public void 동명_버전은_별도_복사하고_원본과_다른_배정을_보존한다(string path)
    {
        var first = Plan();
        Assert.Null(_session.WriteCasting(first, Pick(first), Compose).Problem);
        var other = FakeProject.Make(_temp.Root, "second");
        Put(other, path, path.EndsWith(".wav") ? "wav" : "png");
        File.AppendAllText(Path.Combine(other, path), "new");
        string target = path == Face ? "assets/portraits/leaf" : path;
        var item = _session.StoreContent(other, new(target)).Item!;
        var plan = Plan();
        var next = plan.Options.Single(o => o.Package == item);
        Assert.True(next.SeparateCopy);
        var picks = plan.Fields.ToDictionary(f => f.Key, f => plan.Options.Single(o => o.Path == plan.Saved[f.Key] && o.Package == null));
        string field = plan.Fields.First(f => f.Kind == next.Kind).Key;
        picks[field] = next;
        var original = File.ReadAllBytes(Path.Combine(_project, path));
        Assert.Null(_session.WriteCasting(plan, picks, Compose).Problem);
        Assert.Equal(original, File.ReadAllBytes(Path.Combine(_project, path)));
        Assert.Equal(File.ReadAllBytes(Path.Combine(other, path)), File.ReadAllBytes(Path.Combine(_project, next.Path)));
        var reopened = Plan();
        Assert.DoesNotContain(reopened.Options, o => o.Package == item);
        Assert.Equal(next.Path, reopened.Saved[field]);
        var sources = _session.CheckProduction(_project).Report!.Sources;
        Assert.Contains(sources, s => s.Id == item.Id && s.Target == next.ImportTarget);
        Assert.Contains(item.Id[..8], File.ReadAllText(Path.Combine(_game, Scene)));
        if (path == Face) Assert.Equal(Face, reopened.Saved["speaker/시구레"]);
    }

    [Fact]
    public void 잘못된_창고_이름을_알리고_손상된_선택은_설치하지_않는다()
    {
        var other = FakeProject.Make(_temp.Root, "invalid");
        Put(other, "assets/backgrounds/학교 앞.png", "png");
        Assert.Contains("학교 앞.png", _session.StoreContent(other, new("assets/backgrounds/학교 앞.png")).Problem);
        var plan = Plan();
        Put(_project, "assets/audio/jazz.wav", "broken");
        Assert.Contains("파일 형식", _session.SaveCasting(plan, Pick(plan), false).Problem);
        Assert.False(File.Exists(Path.Combine(_project, Face)));
    }

    [Fact]
    public void 원고_본문_누락과_이전_내보내기를_구분한다()
    {
        Put(_folder, "project.vnproject.json", Manifest.Insert(1, "\"files\":[{\"path\":\"chapters/a.vnstory.json\"}],"));
        var missing = Plan();
        Assert.Contains("누락", missing.DraftProblem);
        Assert.NotNull(_session.WriteCasting(missing, Pick(missing), Compose).Problem);
        Put(_folder, "chapters/a.vnstory.json", """
            {"nodes":[{"script":{"primaryLocale":"ko","lines":[{"id":"ln_1"}],
                "locales":[{"locale":"ko","entries":{"ln_1":{"speaker":"하린","text":"수정된 대사"}}}]}}]}
            """);
        var stale = Plan();
        Assert.NotEqual(missing.Revision, stale.Revision);
        Assert.Contains("ln_1", stale.DraftProblem);
        Assert.NotNull(_session.WriteCasting(stale, Pick(stale), Compose).Problem);
        Assert.False(File.Exists(Path.Combine(_project, Face)));
    }

    [Fact]
    public void 재시작_후_배정과_초안과_누락된_재료를_다시_확인한다()
    {
        var plan = Plan();
        Assert.Null(_session.SaveCasting(plan, Pick(plan), false).Problem);
        var other = new LauncherSession(_paths, new ToolsFile("fake", [Fake.Tool]), new FolderReleaseSource(_temp.Sub("feed")), new FakeStarter(), new(0, 5, 0));
        ProductionReport Read() => other.CheckProduction(_project).Report!;
        var saved = Read();
        Assert.Equal(DraftState.Pending, saved.Plan.State);
        Assert.True(saved.Exported);
        Assert.Single(saved.Sources);
        Assert.Equal(2, saved.Materials.Count(m => m.Credit != null));
        var selected = saved.Plan.Fields.ToDictionary(f => f.Key, f => saved.Plan.Options.Single(o => o.Path == saved.Plan.Saved[f.Key]));
        Assert.Null(other.WriteCasting(saved.Plan, selected, Compose).Problem);
        var complete = Read();
        Assert.Equal(DraftState.Applied, complete.Plan.State);
        Assert.True(complete.HasGameFiles);
        Assert.NotNull(complete.PlayerProblem);
        Assert.False(complete.ReadyToPreview);
        File.Delete(Path.Combine(_project, Face));
        Assert.Equal(2, Read().Materials.Count(m => m.State == MaterialState.Missing));
        Put(_project, Face, "broken");
        Assert.Equal(2, Read().Materials.Count(m => m.State == MaterialState.Invalid));
        File.Delete(Path.Combine(_game, Scene));
        Assert.False(Read().HasGameFiles);
        Assert.Equal(DraftState.Changed, Read().Plan.State);
    }

    [Fact]
    public void 일부_장면만_내보낸_원고는_미완성이다()
    {
        Put(_folder, "project.vnproject.json", Manifest.Replace("학교 앞", "학교 뒤"));
        var check = _session.CheckProduction(_project).Report!;
        Assert.False(check.Exported);
        Assert.Contains("내보낸 장면", check.Next);
        Assert.All(check.Materials, m => Assert.Equal(MaterialState.Unassigned, m.State));
    }

    [Fact]
    public void 출처_파일_오류가_있으면_기존_목록과_배정_대상을_보호한다()
    {
        Put(_project, "ked-sources.json", "{}");
        var plan = Plan();
        Assert.NotNull(_session.SaveCasting(plan, Pick(plan), false).Problem);
        Assert.False(File.Exists(Path.Combine(_project, Face)));
        Assert.False(File.Exists(Path.Combine(_folder, "casting.json")));
        Assert.NotNull(_session.CheckProduction(_project).Report!.SourceProblem);
        Assert.Equal("{}", File.ReadAllText(Path.Combine(_project, "ked-sources.json")));
    }

    [Fact]
    public void 이전_배정은_같은_초안을_재적용해도_유지하고_사라진_그림은_제안하지_않는다()
    {
        var first = Plan();
        Assert.Null(_session.WriteCasting(first, Pick(first), Compose).Problem);
        var next = Plan();
        var picks = Pick(next);
        picks.Remove("speaker/하린");
        picks.Remove("speaker/시구레");
        Assert.Null(_session.SaveCasting(next, picks, false).Problem);
        var changed = Plan();
        Assert.Equal(Face, changed.Previous!["speaker/하린"]);
        Assert.Null(_session.WriteCasting(changed, picks, Compose).Problem);
        Assert.Equal(Face, Plan().Previous!["speaker/하린"]);
        File.Delete(Path.Combine(_project, Face));
        var missing = Plan();
        Assert.Null(missing.Previous);
        Assert.Contains(missing.Warnings, text => text.Contains("불러오기"));
    }
}
