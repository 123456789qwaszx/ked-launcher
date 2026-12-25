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
            var current = bench.Open(new(0,9,1));
            var manager = new MainWindow(current,null,false,launcher:true);
            manager.Show();
            try
            {

                if (manage)
                {
                    Assert.Equal(Screen.Projects, manager.Screen);
                    manager.ProjectDetails.Click("프로젝트 도구");
                    Assert.True(manager.WorkbenchHead.IsEnabled("게임 열기"));
                    Assert.Empty(bench.Starter.Started);
                }
                else
                {
                    Assert.Equal(GameState.Starting,current.EnterGame().State);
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

            var again = new MainWindow(bench.Open(new(0,9,1)),null,false,launcher:true);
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
            var manager = new MainWindow(session,null,false,launcher:true);
            manager.Show();
            try
            {
                manager.ProjectsHead.Click("새 프로젝트");
                ClickTemplate(manager.Templates!, "템플릿 둘러보기");
                manager.ManageTemplates(install: true);
                var dialog = manager.Templates!;
                HeadlessUi.Pump(dialog.Import(zip));
                Dispatcher.UIThread.RunJobs();
                Assert.Null(manager.Templates);
                Assert.Contains("견본 실행", manager.TemplateHead.Buttons);
                Assert.Contains("추가됨", manager.TemplateHead.Lines);
                manager.Nav.Click("프로젝트");
                manager.ProjectsHead.Click("새 프로젝트");
                Assert.Equal("Classic", ProjectPicker(manager.Templates!).SelectedItem);
                EscapeTemplate(manager.Templates!);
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
            var manager = new MainWindow(session,null,false,launcher:true);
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
                var form = Assert.IsType<TemplateWindow>(manager.Templates);
                Assert.Equal(Screen.Projects, manager.Screen);
                RenderShots.Save(form, $"downloaded-{healthy}-{damaged}");
                if (healthy == 0) ClickTemplate(form, "템플릿 둘러보기");
                else
                {
                    Assert.Equal(healthy, ProjectPicker(form).ItemCount);
                    Assert.Equal("Classic", ProjectPicker(form).SelectedItem);
                    if (healthy > 1) Assert.Contains("Cycle", ProjectPicker(form).Items);
                    EscapeTemplate(form);
                    manager.Nav.Click("템플릿");
                }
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
            var manager = new MainWindow(bench.Open(new(0,9,1)),null,false,launcher:true);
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
