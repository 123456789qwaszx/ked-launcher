namespace Kl.Core.Tests;

public sealed partial class ProjectSessionTests
{
    [Fact]
    public async Task Player070OnlyKeepsTheMatchingStarterSelection()
    {
        using Bench bench = new();
        var session = bench.Open();
        await bench.InstallAsync(session, Player, "0.7.0");
        StarterFixture.Prepare(bench.Paths, Player, 7);
        var expected = PlayerTemplate.Standard(new(0, 7, 0));
        Assert.Equal(expected, session.PreferredStarter);
        var made = session.CreateStarter(bench.Work, "새 작품", session.PreferredStarter);
        Assert.True(made.Project != null, made.Problem);
        Assert.Equal(expected, session.SelectedPlayer(made.Project).Template);
        var status = new PlayerStatus(expected, expected.Label, null);
        Assert.Equal(FeatureSupport.Supported, status.Support(PlayerFeature.Stand));
        Assert.Equal(FeatureSupport.Unknown, (status with { Template = expected with { Id = "custom" } }).Support(PlayerFeature.Stand));
        Assert.NotNull(session.CreateStarter(bench.Work, "다른 판", PlayerTemplate.Standard(new(0, 8, 0))).Problem);
    }

    [Fact]
    public async Task 새_작품은_선택과_실행_전에_완성하고_실패해도_기존_작품과_설치를_유지한다()
    {
        using Bench bench = new();
        var session = bench.Open();
        var template = LauncherSession.StarterPlayer;
        string project = FakeProject.Make(bench.Work, "원본");
        string child = FakeProject.AddStory(project, "chapter");
        session.OpenProject(project);
        session.SelectStory(project, "chapter");
        ProjectRead Create(string parent) => session.CreateStarter(parent, "나의 작품", template);
        Assert.Contains("설치", Create(bench.Work).Problem);
        await bench.InstallAsync(session, Player, "0.6.0");
        Assert.NotNull(session.CreateStarter(bench.Work, "다른 판", template with { Version = "0.7.0" }).Problem);
        Assert.NotNull(Create(bench.Work).Problem);
        string assets = StarterFixture.Prepare(bench.Paths, Player);
        foreach (string folder in new[] { project, child, assets, Path.Combine(bench.Work, "없음") })
            Assert.NotNull(Create(folder).Problem);
        foreach (string invalid in new[] { "", "../x", "잘못/된", "a\\b", "CON" })
            Assert.NotNull(session.CreateStarter(bench.Work, invalid, template).Problem);
        if (OperatingSystem.IsLinux() && Directory.Exists("/proc"))
        {
            Assert.NotNull(Create("/proc").Problem);
            Assert.NotNull(session.SaveProjectCopy(session.Project()!.Project!, "/proc", "쓰기 실패").Problem);
        }
        Assert.NotNull(session.SaveProjectCopy(session.Project()!.Project!, assets, "설치 안").Problem);
        var made = Create(bench.Work);
        Assert.True(made.Project != null, made.Problem);
        string folderName = made.Project.Folder;
        string source = Path.Combine(assets, "portraits/maru/a/03.png");
        var original = File.ReadAllBytes(source);
        File.WriteAllText(Path.Combine(folderName, "assets/portraits/maru/a/03.png"), "수정");
        Assert.Contains("같은 이름", Create(bench.Work).Problem);
        Assert.Equal(original, File.ReadAllBytes(source));
        Assert.Equal("수정", File.ReadAllText(Path.Combine(folderName, "assets/portraits/maru/a/03.png")));
        File.WriteAllText(source, "손상");
        Assert.NotNull(session.CreateStarter(bench.Work, "실패", template).Problem);
        Assert.False(Directory.Exists(Path.Combine(bench.Work, "실패")));
        Assert.Empty(Directory.GetDirectories(bench.Work, ".ked-start-*"));
        Assert.Equal(project, Assert.Single(session.RecentProjects));
        Assert.Equal("chapter", session.Workbench()!.Current!.Name);
        Assert.Empty(bench.Starter.Arguments);
    }
}
