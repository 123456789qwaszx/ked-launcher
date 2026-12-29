namespace Kl.Core.Tests;

public sealed partial class ProjectSessionTests
{
    [Fact]
    public void 보관한_연출만_있으면_활성_연출이_아니다()
    {
        using Bench bench = new();
        var root = FakeProject.Make(bench.Work);
        var story = FakeProject.AddStory(root, "chapter");
        var staging = Directory.CreateDirectory(Path.Combine(story, "staging")).FullName;
        File.WriteAllText(Path.Combine(staging, "scene.RETIRED.yarn"), "보관");
        Assert.False(KedProject.Read(root).Project!.Story!.HasStaging);
        File.WriteAllText(Path.Combine(staging, "scene.yarn"), "활성");
        Assert.True(KedProject.Read(root).Project!.Story!.HasStaging);
    }

    [Fact]
    public void 재생_폴더의_보관_파일은_실행과_배포를_막고_보존한다()
    {
        using Bench bench = new();
        var session = bench.Open();
        var root = InstalledGame(bench, session).Folder;
        StorySync.CheckCurrent(root);
        var file = Path.Combine(root, "game", "script", "old.retired.yarn");
        File.WriteAllText(file, "보관");
        Assert.Contains(".retired.yarn", Assert.Throws<InvalidDataException>(() => StorySync.CheckCurrent(root)).Message);
        var play = session.StartGame(root);
        Assert.False(play.Ok);
        Assert.Contains(".retired.yarn", play.Message);
        var review = session.ReviewDistribution(root);
        Assert.Null(review.Review);
        Assert.Contains(".retired.yarn", review.Problem);
        Assert.Empty(bench.Starter.Started);
        Assert.Equal("보관", File.ReadAllText(file));
    }

    [Fact]
    public async Task 인물과_줄_미리보기는_기존_Player가_끝난_뒤에만_전환한다()
    {
        using Bench bench = new();
        var session = bench.Open();
        string root = InstalledGame(bench, session).Folder;
        await bench.InstallAsync(session, Player, "0.6.0");
        session.ObservePlayer(true);
        Assert.True(session.ShowStand(root, Figure).Ok);
        using (File.Open(Path.Combine(root, PlayerLink.LockFileName), FileMode.Create, FileAccess.Write, FileShare.None))
        {
            Assert.False(session.PreviewLine(root, "open").Ok);
            Assert.False(File.Exists(Path.Combine(root, PlayerLink.RequestFileName)));
        }
        Assert.False(session.PreviewLine(root, "open").Ok);
        bench.Starter.ExitsAtOnce = true;
        Assert.True(session.PreviewLine(root, "open").Ok);
        Assert.Equal(2, bench.Starter.Started.Count);
    }

    [Fact]
    public async Task 원고만_바뀌어도_검토가_만료되고_합성_뒤_외부_변경은_다시_검토해도_막는다()
    {
        using Bench bench = new();
        var session = bench.Open();
        string root = InstalledGame(bench, session).Folder;
        await bench.InstallAsync(session, Player, "0.5.1");
        Runtime(bench, new(0, 5, 1));
        string manuscript = session.Project()!.Project!.Story!.Manuscript!;
        var review = session.ReviewDistribution(root);
        Assert.NotNull(review.Review);
        File.AppendAllText(manuscript, " ");
        Assert.Null(session.ExportDistribution(review.Review.ConfirmTerms(), bench.Work, "시험").File);
        File.WriteAllText(Path.Combine(root,"story",".ked-sync.json"),"");
        StorySync.RenameCopy(root);
        Assert.NotNull(session.ReviewDistribution(root).Review);
        File.AppendAllText(manuscript, " ");
        Assert.Null(session.ReviewDistribution(root).Review);
        Assert.False(session.PreviewLine(root, "open").Ok);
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
        var folder = Directory.CreateDirectory(Path.Combine(root, "story", "staging")).FullName;
        string path = Path.Combine(folder, ".composed.json");
        string game = Path.Combine(root, "game/script", "story.yarn");
        File.WriteAllText(path, "{}");
        Assert.Throws<InvalidDataException>(() => StorySync.CheckCurrent(root));
        var files = new Dictionary<string, string> { ["story.yarn"] = CastingBatch.Fingerprint(game)! };
        File.WriteAllText(path, System.Text.Json.JsonSerializer.Serialize(new { files }));
        StorySync.CheckCurrent(root);
        File.AppendAllText(game, "// 수정");
        Assert.Throws<InvalidDataException>(() => StorySync.CheckCurrent(root));
    }
}
