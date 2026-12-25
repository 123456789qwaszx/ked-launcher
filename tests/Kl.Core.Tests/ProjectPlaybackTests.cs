using System.IO.Compression;
using System.Text.Json;

namespace Kl.Core.Tests;

public sealed partial class ProjectSessionTests
{
    [Theory]
    [InlineData("UnityPlayer.dll")]
    [InlineData("Fake_Data/globalgamemanagers")]
    [InlineData("GameAssembly.dll")]
    public async Task 필수_파일을_잃은_실행본은_선택과_실행을_막는다(string file)
    {
        using Bench bench = new();
        var session = bench.Open();
        var project = Game(bench, session);
        await bench.InstallAsync(session, Player, "0.6.0");
        var chosen = Assert.Single(session.ProjectPlayers(project).Items).Template;
        Assert.Null(session.SelectPlayer(project, session.SelectedPlayer(project), chosen));
        var before = session.SelectedPlayer(project);
        File.Delete(Path.Combine(bench.Paths.VersionDirectory(Player, new(0, 6, 0)), file));
        Assert.Contains("필수 파일", session.SelectPlayer(project, before, chosen));
        Assert.Equal(before.Revision, session.SelectedPlayer(project).Revision);
        Assert.False(session.Play(Tale).Ok);
        Assert.Empty(bench.Starter.Started);
    }

    private const string Tale = KedProject.StoryFolderName;
    private static readonly StandTarget Figure = new("rain", "a", "02", "bridge", "sun");

    private static ProjectView InstalledGame(Bench bench, LauncherSession session)
    {
        using TempFolder temp = new();
        var source = TemplateFixture.Package(temp, "classic");
        var path = Path.Combine(source, "ked-template.json");
        File.WriteAllText(path, File.ReadAllText(path).Replace("0.8.2", "0.2.0"));
        var installed = session.InstallTemplate(source);
        Assert.Null(installed.Problem);
        var created = session.CreateTemplateProject(installed.Package!, bench.Work, "검증 작품");
        Assert.Null(created.Problem);
        return session.OpenProject(created.Project!.Folder).Project!;
    }

    private static ProjectView Game(Bench bench, LauncherSession session, string required = "0.5")
    {
        string root = FakeProject.Make(bench.Work, player: required);
        FakeProject.AddStory(root, Tale, manuscript: false, game: true);
        var folder = Path.Combine(root, KedProject.ScriptFolder);
        File.WriteAllText(Directory.GetFiles(folder, "*.progression.json").Single(),
            """{"StartEpisodeId":"one","Nodes":[{"EpisodeId":"one","DialogueEntryId":"Start","NextOptions":[]}]}""");
        File.WriteAllText(Path.Combine(folder, "story.yarn"), "title: Start\n---\n비가 오네. #line:rain_1\n===\n");
        return session.OpenProject(root).Project!;
    }

    private static string Runtime(Bench bench, ToolVersion version)
    {
        var folder = bench.Paths.VersionDirectory(Player, version);
        foreach (var file in new[] { Fake.Run, "UnityPlayer.dll", "GameAssembly.dll", "Fake_Data/globalgamemanagers" })
        {
            string path = Path.Combine(folder, file);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, version.ToString());
        }
        var export = Directory.CreateDirectory(Path.Combine(bench.Paths.Root, "export")).FullName;
        File.WriteAllText(Path.Combine(export, "KedStart.exe"), "start");
        return Path.Combine(folder, Fake.Run);
    }

    [Fact]
    public async Task 게임과_인물과_미리보기와_배포는_작품의_실행본을_공유한다()
    {
        using Bench bench = new();
        bench.Starter.ExitsAtOnce = true;
        var session = bench.Open();
        var project = Game(bench, session);
        var root = project.Folder;
        await bench.InstallAsync(session, Player, "0.5.1");
        await bench.InstallAsync(session, Player, "0.6.0");
        var common = Runtime(bench, new(0, 5, 1));
        var pinned = Runtime(bench, new(0, 6, 0));
        session.Pick(Player, new(0, 5, 1));
        bench.Locations.Write("player", common);
        var path = bench.Locations.FileOf("player");
        var original = File.ReadAllBytes(path);
        var selected = PlayerTemplate.Standard(new(0, 6, 0));
        Assert.Null(session.SelectPlayer(project, session.SelectedPlayer(project), selected));
        Assert.True(session.Play(Tale).Ok);
        Assert.True(session.ShowStand(root, Figure).Ok);
        Assert.True(session.PreviewLine(root, Tale, "rain_1").Ok);
        Assert.Equal(3, bench.Starter.Started.Count);
        Assert.All(bench.Starter.Started, item => Assert.Equal(pinned, item.File));
        Assert.Equal(["--project", root, "--stand", "rain:a:02", "--background", "bridge", "--beside", "sun"], bench.Starter.Arguments[1]);
        Assert.Equal(["--project", root, "--preview-line", "line:rain_1"], bench.Starter.Arguments[2]);
        var (review, error) = session.ReviewDistribution(root, Tale);
        Assert.Null(error);
        Assert.Equal(selected.Label, review!.Player);
        var (zip, problem) = session.ExportDistribution(review, bench.Work, "출력");
        Assert.Null(problem);
        using var archive = ZipFile.OpenRead(zip!);
        using var exe = new StreamReader(archive.GetEntry("Player/" + Fake.Run)!.Open());
        Assert.Equal("0.6.0", exe.ReadToEnd());
        Assert.Equal(original, File.ReadAllBytes(path));
        Assert.DoesNotContain(bench.Work, File.ReadAllText(Path.Combine(root, "ked-player.json")));
        File.Delete(pinned);
        Assert.False(session.Play(Tale).Ok);
        Assert.False(session.ShowStand(root, Figure).Ok);
        Assert.False(session.PreviewLine(root, Tale, "rain_1").Ok);
        Assert.NotNull(session.ReviewDistribution(root, Tale).Problem);
        Assert.Equal(3, bench.Starter.Started.Count);
    }

    [Fact]
    public async Task 이전판에서_줄_미리보기를_일반_재생으로_대체하지_않는다()
    {
        using Bench bench = new();
        var session = bench.Open();
        string root = Game(bench, session).Folder;
        await bench.InstallAsync(session, Player, "0.5.1");
        Assert.Equal(FeatureSupport.Unsupported, session.PlaybackStatus(session.Project()!.Project!).Support(PlayerFeature.PreviewLine));
        string save = Path.Combine(root, "save.json");
        File.WriteAllText(save, "keep");
        Assert.Contains("지원하지", session.PreviewLine(root, Tale, "rain_1").Message);
        Assert.Empty(bench.Starter.Started);
        Assert.True(session.ShowStand(root, Figure).Ok);
        using var held = File.Open(Path.Combine(root, PlayerLink.LockFileName), FileMode.Create, FileAccess.Write, FileShare.None);
        Assert.False(session.PreviewLine(root, Tale, "rain_1").Ok);
        Assert.Single(bench.Starter.Started);
        Assert.False(File.Exists(Path.Combine(root, PlayerLink.RequestFileName)));
        Assert.Equal("keep", File.ReadAllText(save));
    }

    [Fact]
    public async Task 실행본이_확인된_경우에만_요청을_보내고_실시간_충돌을_막는다()
    {
        using Bench bench = new();
        var session = bench.Open();
        var project = Game(bench, session);
        string root = project.Folder;
        await bench.InstallAsync(session, Player, "0.5.1");
        await bench.InstallAsync(session, Player, "0.6.0");
        var selection = session.SelectedPlayer(project);
        string request = Path.Combine(root, PlayerLink.RequestFileName);
        using (File.Open(Path.Combine(root, PlayerLink.LockFileName), FileMode.Create, FileAccess.Write, FileShare.None))
        {
            Assert.False(session.Play(Tale).Ok);
            Assert.False(session.PreviewLine(root, Tale, "rain_1").Ok);
            Assert.False(File.Exists(request));
        }
        Assert.True(session.Play(Tale).Ok);
        Assert.Equal(PlayOutcome.Starting, session.ShowStand(root, Figure).Outcome);
        using var held = File.Open(Path.Combine(root, PlayerLink.LockFileName), FileMode.Open, FileAccess.Write, FileShare.None);
        Assert.Contains("닫고", session.Pick(Player, new(0, 5, 1)));
        Assert.False(session.Remove(Player, new(0, 6, 0)).Ok);
        Assert.Equal(new ToolVersion(0, 6, 0), session.InstalledPlayer);
        Assert.Contains("닫고", session.SelectPlayer(project, selection, PlayerTemplate.Standard(new(0, 6, 0))));
        Assert.Equal(selection, session.SelectedPlayer(project));
        Assert.Equal(PlayOutcome.Requested, session.PreviewLine(root, Tale, "line:rain_1").Outcome);
        string text = File.ReadAllText(request);
        Assert.Equal("{\"previewLine\":\"line:rain_1\"}\n", text);
        Assert.False(session.ShowStand(root, Figure, DateTime.UnixEpoch).Ok);
        Assert.Equal(text, File.ReadAllText(request));
        Assert.True(session.ShowStand(root, Figure, File.GetLastWriteTimeUtc(request)).Ok);
        using var doc = JsonDocument.Parse(File.ReadAllBytes(request));
        var stand = doc.RootElement.GetProperty("stand");
        Assert.Equal("sun", stand.GetProperty("beside").GetProperty("character").GetString());
        Assert.Equal("02", stand.GetProperty("expression").GetString());
        Assert.Single(bench.Starter.Started);
        Assert.Empty(Directory.GetFiles(root, "*.tmp"));
    }

    [Fact]
    public async Task 기본판이_호환되지_않으면_선택을_확정하거나_실행하지_않는다()
    {
        using Bench bench = new();
        var session = bench.Open();
        var project = Game(bench, session, "0.6");
        await bench.InstallAsync(session, Player, "0.5.1");
        Assert.False(session.Play(Tale).Ok);
        Assert.False(session.Workbench()!.Play.CanPlay);
        Assert.NotNull(session.SelectPlayer(project, session.SelectedPlayer(project), null));
        Assert.Empty(bench.Starter.Started);
        Assert.False(File.Exists(Path.Combine(project.Folder, "ked-player.json")));
    }

    [Fact]
    public async Task 다른_이야기에_같은_줄이_있거나_대상이_없으면_미리보기를_막는다()
    {
        using Bench bench = new();
        var session = bench.Open();
        string root = Game(bench, session).Folder;
        await bench.InstallAsync(session, Player, "0.6.0");
        Assert.False(session.PreviewLine(root, Tale, "none").Ok);
        FakeProject.AddStory(root, "second", game: true);
        File.WriteAllText(Path.Combine(root, "game/script/other.yarn"), "대사 #line:rain_1\n");
        Assert.False(session.PreviewLine(root, Tale, "rain_1").Ok);
        Assert.Empty(bench.Starter.Started);
    }

    [Fact]
    public void 외부판은_제품_버전이_같아도_편집_기능을_추정하지_않는다()
    {
        using Bench bench = new();
        var session = bench.Open();
        var project = Game(bench, session);
        var exe = Path.Combine(bench.Work, "external.exe");
        File.WriteAllText(exe, "other");
        var item = session.RegisterPlayer("custom", "0.6.0", "0.5", exe).Item!;
        Assert.Null(session.ApplyContent(project.Folder, item).Problem);
        Assert.Null(session.SelectPlayer(project, session.SelectedPlayer(project), item.Player));
        Assert.Equal(FeatureSupport.Unknown, session.PlaybackStatus(project).Support(PlayerFeature.Stand));
        Assert.False(session.PreviewLine(project.Folder, Tale, "rain_1").Ok);
        Assert.False(session.ShowStand(project.Folder, Figure).Ok);
        Assert.Empty(bench.Starter.Started);
        Assert.True(session.Play(Tale).Ok);
        Assert.Equal(exe, Assert.Single(bench.Starter.Started).File);
    }
}
