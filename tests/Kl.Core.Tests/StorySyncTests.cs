namespace Kl.Core.Tests;

public sealed partial class ProjectSessionTests
{
    [Fact]
    public void 열린_원고를_저장할_때_최신_연출은_유지하고_외부_원고와_게임_충돌은_막는다()
    {
        using Bench bench = new();
        var root = Game(bench, bench.Open()).Folder;
        var manuscript = Prepare(root);
        var stage = Directory.CreateDirectory(Path.Combine(root, "stories", Tale, "staging")).FullName;
        var game = Path.Combine(root, "game", "story", Tale, "story.yarn");
        var script = File.ReadAllText(game);
        void Compose(int n)
        {
            string text = script.Replace("---\n", $"---\n<<at start pause {n}fr>>\n");
            File.WriteAllText(Path.Combine(stage, "story.yarn"), text);
            File.WriteAllText(game, text);
            var files = new Dictionary<string, string> { ["story.yarn"] = CastingBatch.Fingerprint(game)! };
            File.WriteAllText(Path.Combine(stage, ".composed.json"), System.Text.Json.JsonSerializer.Serialize(new { files }));
        }
        var sync = new StorySync(root, Tale);
        Compose(1);  // 원고를 연 뒤 첫 연출을 만든 경우
        SyncResult Save() => sync.Save("rain_1", "저장", null, _ => { }, copy =>
        {
            Assert.Equal(File.ReadAllText(game), File.ReadAllText(Path.Combine(copy, "stories", Tale, "staging", "story.yarn")));
            return new([], null, []);
        });
        Assert.True(Save().Saved);
        Compose(2);
        Assert.Throws<InvalidDataException>(() => StorySync.CheckCurrent(root, Tale));
        Assert.True(Save().Saved);
        StorySync.CheckCurrent(root, Tale);
        Assert.Contains("pause 2fr", File.ReadAllText(game));
        File.AppendAllText(Path.Combine(stage, "story.yarn"), "// 미합성");
        Assert.Throws<InvalidDataException>(() => Save());
        Compose(3);
        File.AppendAllText(game, "// 수동 변경");
        Assert.Throws<InvalidDataException>(() => Save());
        Compose(4);
        File.Delete(Path.Combine(stage, "story.yarn"));
        Assert.Throws<InvalidDataException>(() => Save());
        Compose(5);
        File.AppendAllText(manuscript, " ");
        Assert.Throws<InvalidDataException>(() => Save());
    }

    [Fact]
    public void Director의_빈_대사도_연출과_저장_미리보기에서_같은_줄로_찾는다()
    {
        using Bench bench = new();
        var project = Game(bench, bench.Open());
        var root = project.Folder;
        Prepare(root);
        var file = Path.Combine(root, "game", "story", Tale, "story.yarn");
        const string blank = "title: Start\n---\n  \u00a0 #line:rain_1\n===\n";
        var draft = CastingDraft.Render("story.yarn", blank, new Dictionary<string, string>
        {
            ["background/story.yarn"] = "assets/backgrounds/sky.png",
        });
        Assert.Contains("\n  <<at start bg_spawn bg_main sky>>", draft);
        Assert.Contains("  \u00a0 #line:rain_1", draft);
        File.WriteAllText(file, blank);
        Assert.True(DistributionStory.HasUniqueLine(project, Tale, "rain_1"));
        Assert.Equal("rain_1", DistributionStory.DialogueExample(root, Tale));
        var save = new StorySync(root, Tale).Save("rain_1", "빈 대사", null, _ => { }, _ => new([], null, []));
        Assert.True(save.Saved);
        StorySync.CheckCurrent(root, Tale);
        File.WriteAllText(file, blank.Replace("\u00a0", ""));
        Assert.False(DistributionStory.HasUniqueLine(project, Tale, "rain_1"));
        File.WriteAllText(file, blank.Replace("===", "  \u00a0 #line:rain_1\n==="));
        Assert.False(DistributionStory.HasUniqueLine(project, Tale, "rain_1"));
    }

    [Fact]
    public async Task 인물과_줄_미리보기는_기존_Player가_끝난_뒤에만_전환한다()
    {
        using Bench bench = new();
        var session = bench.Open();
        string root = Game(bench, session).Folder;
        await bench.InstallAsync(session, Player, "0.6.0");
        session.ObservePlayer(true);
        Assert.True(session.ShowStand(root, Figure).Ok);
        using (File.Open(Path.Combine(root, PlayerLink.LockFileName), FileMode.Create, FileAccess.Write, FileShare.None))
        {
            Assert.False(session.PreviewLine(root, Tale, "rain_1").Ok);
            Assert.False(File.Exists(Path.Combine(root, PlayerLink.RequestFileName)));
        }
        Assert.False(session.PreviewLine(root, Tale, "rain_1").Ok);
        bench.Starter.ExitsAtOnce = true;
        Assert.True(session.PreviewLine(root, Tale, "rain_1").Ok);
        Assert.Equal(2, bench.Starter.Started.Count);
    }

    [Fact]
    public async Task 원고만_바뀌어도_검토가_만료되고_합성_뒤_외부_변경은_다시_검토해도_막는다()
    {
        using Bench bench = new();
        var session = bench.Open();
        string root = Game(bench, session).Folder;
        await bench.InstallAsync(session, Player, "0.5.1");
        Runtime(bench, new(0, 5, 1));
        string manuscript = Prepare(root);
        var review = session.ReviewDistribution(root, Tale);
        Assert.NotNull(review.Review);
        File.AppendAllText(manuscript, " ");
        Assert.Null(session.ExportDistribution(review.Review, bench.Work, "시험").File);
        var sync = new StorySync(root, Tale);
        var save = sync.Save("rain_1", "수정", null,
            copy => File.AppendAllText(Path.Combine(copy, Path.GetRelativePath(root, manuscript)), " "),
            _ => new([], null, []));
        Assert.True(save.Saved);
        Assert.NotNull(session.ReviewDistribution(root, Tale).Review);
        File.AppendAllText(manuscript, " ");
        Assert.True(sync.Changed);
        Assert.Null(session.ReviewDistribution(root, Tale).Review);
        Assert.False(session.PreviewLine(root, Tale, "rain_1").Ok);
    }

    private static string Prepare(string root)
    {
        var folder = Path.Combine(root, "stories", Tale);
        string export = Directory.CreateDirectory(Path.Combine(folder, "exported")).FullName;
        foreach (var p in Directory.GetFiles(Path.Combine(root, "game", "story", Tale), "*.progression.json"))
            File.Copy(p, Path.Combine(export, Path.GetFileName(p)));
        string source = Path.Combine(Directory.CreateDirectory(Path.Combine(folder, "story")).FullName, "one.vnstory.json");
        File.WriteAllText(source, "{}");
        return source;
    }

    [Fact]
    public void 내보내기_실패와_참조_누락과_검사_중_외부_변경은_원본에_쓰지_않는다()
    {
        using Bench bench = new();
        string root = Game(bench, bench.Open()).Folder;
        string source = Prepare(root);
        string game = Path.Combine(root, "game", "story", Tale, "story.yarn");
        string original = File.ReadAllText(game);
        var sync = new StorySync(root, Tale);
        void Edit(string copy) => File.AppendAllText(Path.Combine(copy, Path.GetRelativePath(root, source)), " ");
        Assert.Throws<IOException>(() => sync.Save("rain_1", "수정", null, copy =>
        {
            Edit(copy);
            throw new IOException();
        }, _ => throw new InvalidOperationException()));
        Assert.Throws<InvalidDataException>(() => sync.Save("rain_1", "수정", null, Edit, copy =>
        {
            File.AppendAllText(Path.Combine(copy, Path.GetRelativePath(root, game)), "<<bgm missing>>\n");
            return new([], null, []);
        }));
        Assert.Equal(original, File.ReadAllText(game));
        Assert.Throws<IOException>(() => sync.Save("rain_1", "수정", null, Edit, _ =>
        {
            File.AppendAllText(game, "// 외부");
            return new([], null, []);
        }));
        Assert.Equal(original + "// 외부", File.ReadAllText(game));
        Assert.Equal("{}", File.ReadAllText(source));
        Assert.Empty(Directory.GetDirectories(root, ".ked-cast-*"));
    }

    [Fact]
    public void 보관소를_비운_뒤_교체가_실패하면_보관한_연출도_복구한다()
    {
        using Bench bench = new();
        string archive = Path.Combine(bench.Work, "scene.retired.yarn");
        File.WriteAllText(archive, "기존 연출");
        using var batch = new CastingBatch(bench.Work);
        batch.Remove(archive, CastingBatch.Fingerprint(archive)!);
        batch.Add(Path.Combine(batch.Root, "missing"), Path.Combine(bench.Work, "new.yarn"));
        Assert.ThrowsAny<IOException>(() => batch.Commit());
        Assert.Equal("기존 연출", File.ReadAllText(archive));
    }

    [Fact]
    public void 첫_저장_전에도_수동으로_바꾼_게임과_손상된_합성_기록을_검출한다()
    {
        using Bench bench = new();
        string root = Game(bench, bench.Open()).Folder;
        var folder = Directory.CreateDirectory(Path.Combine(root, "stories", Tale, "staging")).FullName;
        string path = Path.Combine(folder, ".composed.json");
        string game = Path.Combine(root, "game", "story", Tale, "story.yarn");
        File.WriteAllText(path, "{}");
        Assert.Throws<InvalidDataException>(() => StorySync.CheckCurrent(root, Tale));
        var files = new Dictionary<string, string> { ["story.yarn"] = CastingBatch.Fingerprint(game)! };
        File.WriteAllText(path, System.Text.Json.JsonSerializer.Serialize(new { files }));
        StorySync.CheckCurrent(root, Tale);
        File.AppendAllText(game, "// 수정");
        Assert.Throws<InvalidDataException>(() => StorySync.CheckCurrent(root, Tale));
    }
}
