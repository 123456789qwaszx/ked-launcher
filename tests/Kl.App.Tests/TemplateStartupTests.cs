using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Kl.Core;
using Kl.Core.Tests;

namespace Kl.App.Tests;

public sealed partial class ProjectWindowTests
{
    [Fact]
    public void HomeScreenRunsTheClickedRowAndKeepsTheOtherProjectClosed()
    {
        using Bench bench = new();
        using TempFolder temp = new();
        var session = bench.Open(new(0, 9, 1));
        var classic = session.InstallTemplate(TemplateFixture.Package(temp, "classic")).Package!;
        var cycle = session.InstallTemplate(TemplateFixture.Package(temp, "cycle")).Package!;
        var target = session.CreateTemplateProject(classic, bench.Work, "모래 시장").Project!;
        var other = session.CreateTemplateProject(cycle, bench.Work, "여름의 끝").Project!;
        var first = session.CreateTemplateProject(classic, bench.Work, "밤의 방송실").Project!;
        foreach (var p in new[] { target, other, first }) session.OpenProject(p.Folder);
        session.PinProject(first.Folder, true);
        HeadlessUi.Run(() =>
        {
            var window = new MainWindow(session, null, false);
            window.Show();
            try
            {
                Assert.Equal(first.Folder, window.ProjectDetails.Tool);
                Assert.Empty(bench.Starter.Started);
                RenderShots.Save(window, "project-center");
                window.Width = 820;
                window.Height = 520;
                Dispatcher.UIThread.RunJobs();
                RenderShots.Save(window, "project-center-small");
                var row = window.ProjectRows.Single(r => r.Tool == target.Folder);
                Assert.True(row.IsEnabled("실행"));
                Assert.True(row.IsEnabled("작업 공간"));
                row.Click("실행");
                Assert.Equal(target.Folder, window.ProjectDetails.Tool);
                Assert.Null(session.WorkspaceFolder);
                Assert.False(window.ProjectRows.Single(r => r.Tool == other.Folder).IsEnabled("실행"));
                window.ProjectDetails.Click("게임 실행");
                Assert.Equal(target.Folder, Assert.Single(bench.Starter.Arguments)[1]);
                bench.Starter.ExitsAtOnce = true;
                window.RefreshStart();
                Assert.True(window.ProjectRows.Single(r => r.Tool == other.Folder).IsEnabled("실행"));
            }
            finally { window.Close(); }
        });
    }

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
        HeadlessUi.Run(() =>
        {
            var current = bench.Open(new(0,9,1));
            var manager = new MainWindow(current,null,false);
            manager.Show();
            try
            {

                if (manage)
                {
                    Assert.Equal(Screen.Projects, manager.Screen);
                    Assert.True(manager.ProjectDetails.IsEnabled("작업 공간 열기"));
                    Assert.Empty(bench.Starter.Started);
                }
                else
                {
                    Assert.True(manager.ProjectDetails.IsEnabled("게임 실행"));
                    manager.ProjectDetails.Click("게임 실행");
                    manager.ProjectDetails.Click("게임 실행");
                    var args = Assert.Single(bench.Starter.Arguments);
                    Assert.Equal(project.Folder, args[1]);
                    Assert.Contains("studioHome", args);
                    Assert.DoesNotContain("--story", args);
                }
            }
            finally { manager.Close(); }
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
                    Assert.Empty(manager.OwnedWindows);
                    Assert.Contains("새 프로젝트", manager.ProjectsHead.Buttons);
                    Assert.Empty(bench.Starter.Arguments);
                }
                else
                {
                    var manager = Assert.IsType<MainWindow>(start);
                    for (int i = 0; i < 100 && !manager.ProjectsHead.Buttons.Contains("견본으로"); i++) HeadlessUi.Pump(Task.Delay(30));
                    Assert.Contains("견본으로",manager.ProjectsHead.Buttons);
                    var args = Assert.Single(bench.Starter.Arguments);
                    Assert.Contains("studioHome", args);
                    Assert.DoesNotContain("--story", args);
                    Assert.StartsWith(bench.Paths.SamplesDirectory, args[1]);
                    RenderShots.Save(manager, "first-sample");
                }
                Assert.Empty(session.RecentProjects);
            }
            finally { bench.Starter.ExitsAtOnce = true; start.Close(); }

            var again = new MainWindow(bench.Open(new(0,9,1)),null,false);
            again.Show();
            try
            {
                Assert.Contains("새 프로젝트",again.ProjectsHead.Buttons);
                Assert.Equal(manage ? 0 : 1, bench.Starter.Started.Count);
            }
            finally { again.Close(); }
        });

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
            var manager = new MainWindow(session,null,false);
            manager.Show();
            try
            {
                manager.ProjectsHead.Click("새 프로젝트");
                ClickTemplate(CreationPage(manager), "템플릿 가져오기…");
                var dialog = manager.Templates!;
                HeadlessUi.Pump(dialog.Import(zip));
                Dispatcher.UIThread.RunJobs();
                Assert.Null(manager.Templates);
                Assert.Equal("Classic", SelectedCard(CreationPage(manager)));
                Assert.True(TemplateButton(manager, "프로젝트 만들기").IsEnabled);
                EscapeTemplate(manager);
                manager.ProjectsHead.Click("새 프로젝트");
                Assert.Equal("Classic", SelectedCard(CreationPage(manager)));
                EscapeTemplate(manager);
                manager.Close();

                Assert.Empty(bench.Starter.Started);
                Assert.False(Directory.Exists(bench.Paths.SamplesDirectory));
            }
            finally { manager.Templates?.Close(); manager.Close(); }
        });
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public async Task LauncherCountsPlayableGamesEvenWithPlayerAndBrokenInstalls(int healthy, bool damaged)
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
            var manager = new MainWindow(session,null,false);
            manager.Show();
            try
            {
                if (healthy == 0)
                {

                    manager.ManageTemplates();
                    Dispatcher.UIThread.RunJobs();
                    var recovery = Assert.IsType<TemplateWindow>(manager.Templates);
                    Assert.True(TemplateButton(recovery, "폴더 가져오기").IsFocused);
                    EscapeTemplate(recovery);
                }



                Assert.Contains("새 프로젝트", manager.ProjectsHead.Buttons);
                manager.ProjectsHead.Click("새 프로젝트");
                var form = CreationPage(manager);
                RenderShots.Save(form, $"downloaded-{healthy}-{damaged}");
                Assert.Equal(healthy > 0, TemplateButton(form, "프로젝트 만들기").IsEnabled);
                Assert.Equal("Classic", SelectedCard(form));
                SelectCard(form, "Cycle");
                Assert.Equal(healthy > 1, TemplateButton(form, "프로젝트 만들기").IsEnabled);
                EscapeTemplate(form);
                manager.Nav.Click("템플릿");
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
            finally { manager.Templates?.Close(); manager.Close(); }
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void LostWorkspaceOffersRecoveryInLauncher(bool malformed)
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
            var manager = new MainWindow(bench.Open(new(0,9,1)),null,false);
            manager.Show();
            try
            {

                string command = malformed ? "작품 폴더 열기" : "작품 다시 찾기";


                Assert.Contains(command, manager.ProjectsHead.Buttons);
                Assert.Empty(bench.Starter.Started);
            }
            finally { manager.Close(); }
        });
        if (malformed) Assert.Equal("{", File.ReadAllText(bench.Paths.StateFile));
    }
}
