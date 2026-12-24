using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Kl.Core;
using Kl.Core.Tests;

namespace Kl.App.Tests;

public sealed partial class ProjectWindowTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SelectedWorkStartsAtHomeAndManageNeverLaunchesIt(bool manage)
    {
        using Bench bench = new();
        using TempFolder temp = new();
        var session = bench.Open(new(0, 9, 1));
        var game = session.InstallTemplate(TemplateFixture.Package(temp, "classic")).Package!;
        TemplateFixture.First(bench.Paths, session.InstallTemplate(TemplateFixture.Package(temp, "cycle")).Package!);
        var project = session.CreateTemplateProject(game, bench.Work, "밤의 방송실").Project!;
        session.OpenProject(project.Folder);
        session.SelectStory(project.Folder, game.Manifest.Story);
        HeadlessUi.Run(() =>
        {
            var bar = new CompanionWindow(bench.Open(new(0, 9, 1)), manage);
            bar.Show();
            try
            {
                CheckTemplate(bar, "밤의 방송실 · Classic", Look.Ok, manage ? "게임 열기" : "게임으로");
                if (manage)
                {
                    Assert.Equal(Screen.Projects, bar.Manager!.Screen);
                    bar.Manager.ProjectDetails.Click("작업 공간 열기");
                    Assert.True(bar.Manager.WorkbenchHead.IsEnabled("게임 열기"));
                    Assert.Empty(bench.Starter.Started);
                }
                else
                {
                    var args = Assert.Single(bench.Starter.Arguments);
                    Assert.Equal(project.Folder, args[1]);
                    Assert.Contains("studioHome", args);
                    Assert.DoesNotContain("--story", args);
                }
            }
            finally { bar.Close(); }
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FirstTemplateOpensOnlyItsTitleOnceUnlessManaging(bool manage)
    {
        using Bench bench = new();
        using TempFolder temp = new();
        var session = bench.Open(new(0, 9, 1));
        var game = session.InstallTemplate(TemplateFixture.Package(temp, "classic")).Package!;
        TemplateFixture.First(bench.Paths, game);
        HeadlessUi.Run(() =>
        {
            var start = WorkspaceStart.CreateWindow(manage ? [] : ["--workspace"], session, null);
            start.Show();
            try
            {
                if (manage)
                {
                    var manager = Assert.IsType<MainWindow>(start);
                    Assert.Null(manager.WorkspaceWindow);
                    Assert.Contains("새 프로젝트", manager.ProjectsHead.Buttons);
                    Assert.Empty(bench.Starter.Arguments);
                }
                else
                {
                    var bar = Assert.IsType<CompanionWindow>(start);
                    for (int i = 0; i < 100 && !TemplateReady(bar); i++) HeadlessUi.Pump(Task.Delay(30));
                    CheckTemplate(bar, "Classic · 견본", Look.Ok, "견본으로");
                    ClickBar(bar, "게임 구성");
                    Assert.Contains("견본으로", bar.Manager!.ProjectsHead.Buttons);
                    ClickBar(bar, "견본으로");
                    var args = Assert.Single(bench.Starter.Arguments);
                    Assert.Contains("studioHome", args);
                    Assert.DoesNotContain("--story", args);
                    Assert.StartsWith(bench.Paths.SamplesDirectory, args[1]);
                    RenderShots.Save(bar, "first-sample");
                }
                Assert.Empty(session.RecentProjects);
            }
            finally { bench.Starter.ExitsAtOnce = true; start.Close(); }

            var again = new CompanionWindow(bench.Open(new(0, 9, 1)));
            again.Show();
            try
            {
                CheckTemplate(again, "프로젝트", Look.Soft, "새 프로젝트");
                Assert.Equal(manage ? 0 : 1, bench.Starter.Started.Count);
            }
            finally { again.Close(); }
        });

        static bool TemplateReady(CompanionWindow bar) =>
            bar.GetVisualDescendants().OfType<Button>().Any(b => b.Content is "견본으로");
    }

    [Fact]
    public void ImportThenCloseOnlyUpdatesTheAvailableActions()
    {
        using Bench bench = new();
        using TempFolder temp = new();
        var session = bench.Open(new(0, 9, 1));
        var zip = Path.Combine(bench.Work, "game.zip");
        System.IO.Compression.ZipFile.CreateFromDirectory(TemplateFixture.Package(temp, "classic"), zip);
        HeadlessUi.Run(() =>
        {
            var bar = new CompanionWindow(session);
            bar.Show();
            try
            {
                ClickBar(bar, "새 프로젝트");
                bar.Manager!.DownloadedTemplates!.Click("템플릿 둘러보기");
                bar.Manager!.ManageTemplates(install: true);
                var dialog = bar.Manager!.Templates!;
                HeadlessUi.Pump(dialog.Import(zip));
                Dispatcher.UIThread.RunJobs();
                Assert.Null(bar.Manager.Templates);
                Assert.Contains("견본 실행", bar.Manager.TemplateHead.Buttons);
                Assert.Contains("추가됨", bar.Manager.TemplateHead.Lines);
                bar.Manager.Nav.Click("프로젝트");
                Assert.Contains(CatalogTemplate.Classic, bar.Manager.DownloadedTemplates!.Buttons);
                bar.Manager.Close();
                CheckTemplate(bar, "프로젝트", Look.Soft, "새 프로젝트");
                Assert.Empty(bench.Starter.Started);
                Assert.False(Directory.Exists(bench.Paths.SamplesDirectory));
            }
            finally { bar.Manager?.Templates?.Close(); bar.Close(); }
        });
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public async Task BothWindowsCountPlayableGamesEvenWithPlayerAndBrokenInstalls(int healthy, bool damaged)
    {
        using Bench bench = new();
        using TempFolder temp = new();
        var session = bench.Open(new(0, 9, 1));
        await bench.InstallAsync(session, Player, "Player");
        Bundle(bench, "0.1.0", "day");
        Assert.True(session.HasPlayerSample);
        if (healthy > 0) Assert.Null(session.InstallTemplate(TemplateFixture.Package(temp, "classic")).Problem);
        if (healthy > 1) Assert.Null(session.InstallTemplate(TemplateFixture.Package(temp, "cycle")).Problem);
        if (damaged) Directory.CreateDirectory(Path.Combine(bench.Paths.Root, "templates", "ked-template-classic", "0.1.0"));
        HeadlessUi.Run(() =>
        {
            var bar = new CompanionWindow(session);
            bar.Show();
            try
            {
                if (healthy == 0)
                {
                    CheckTemplate(bar, "설치 복구 필요", Look.Blocked, "설치 복구");
                    ClickBar(bar, "설치 복구");
                    var recovery = Assert.IsType<TemplateWindow>(bar.Manager!.Templates);
                    Assert.True(TemplateButton(recovery, "폴더 가져오기").IsFocused);
                    EscapeTemplate(recovery);
                }
                else CheckTemplate(bar, "프로젝트", Look.Soft, "새 프로젝트");
                ClickBar(bar, "게임 구성");
                var manager = bar.Manager!;
                Assert.Contains("새 프로젝트", manager.ProjectsHead.Buttons);
                manager.ProjectsHead.Click("새 프로젝트");
                Assert.Null(manager.Templates);
                Assert.Equal(Screen.Projects, manager.Screen);
                var picker = Assert.IsType<CardView>(manager.DownloadedTemplates);
                Assert.Equal(healthy > 0, picker.Buttons.Contains(CatalogTemplate.Classic));
                Assert.Equal(healthy > 1, picker.Buttons.Contains(CatalogTemplate.Cycle));
                if (RenderShots.Enabled)
                {
                    HeadlessUi.Pump(Task.Delay(100));
                    RenderShots.Save(manager, $"downloaded-{healthy}-{damaged}");
                }
                picker.Click("템플릿 둘러보기");
                Assert.Equal(2, manager.TemplateRows.Count);
                Assert.Equal(damaged, manager.TemplateHead.Buttons.Any(b => b.Contains("설치 확인")));
                Assert.DoesNotContain(manager.TemplateRows, row => row.Buttons.Contains("견본 실행"));
                RenderShots.Save(manager, $"library-{healthy}-{damaged}");
                manager.TemplateRows[0].Open();
                Assert.Equal(healthy > 0, manager.TemplateHead.Buttons.Contains("이 템플릿으로 만들기…"));
                Assert.DoesNotContain("체험하기", manager.TemplateHead.Buttons);
                Assert.Empty(bench.Starter.Started);
                Assert.Null(session.Project());
            }
            finally { bar.Manager?.Templates?.Close(); bar.Close(); }
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void LostWorkspaceOffersRecoveryInBothWindows(bool malformed)
    {
        using Bench bench = new();
        using TempFolder temp = new();
        var session = bench.Open(new(0, 9, 1));
        TemplateFixture.First(bench.Paths, session.InstallTemplate(TemplateFixture.Package(temp, "classic")).Package!);
        if (malformed) File.WriteAllText(bench.Paths.StateFile, "{");
        else
        {
            var root = FakeProject.Make(bench.Work);
            session.OpenProject(root);
            Directory.Move(root, root + "-moved");
        }
        HeadlessUi.Run(() =>
        {
            var bar = new CompanionWindow(bench.Open(new(0, 9, 1)));
            bar.Show();
            try
            {
                ClickBar(bar, "게임 구성");
                string command = malformed ? "작품 폴더 열기" : "작품 다시 찾기";
                CheckTemplate(bar, malformed ? "최근 작품 목록을 읽지 못했습니다" : "최근 작품을 열 수 없습니다", Look.Blocked, command);
                var manager = bar.Manager!;
                Assert.Contains(command, manager.ProjectsHead.Buttons);
                Assert.Empty(bench.Starter.Started);
            }
            finally { bar.Close(); }
        });
        if (malformed) Assert.Equal("{", File.ReadAllText(bench.Paths.StateFile));
    }
}
