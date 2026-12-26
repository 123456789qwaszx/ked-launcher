using Avalonia.Controls;
using Avalonia.Automation;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Avalonia.Input;
using Avalonia.Threading;
using Kl.Core.Tests;

namespace Kl.App.Tests;

public sealed partial class ProjectWindowTests
{
    [Fact]
    public void RegisterSortAndManageWithoutStartingWorkbench()
    {
        using Bench bench = new();
        var first = FakeProject.Make(bench.Work, "moon", "달빛 아래의 약속");
        var other = FakeProject.Make(bench.Work, "garden", "새벽의 정원");
        var third = FakeProject.Make(bench.Work, "train", "마지막 열차");
        var session = bench.Open();
        session.OpenProject(first);
        HeadlessUi.Run(() =>
        {
            var w = new MainWindow(session, null, false, launcher: true);
            w.Show();
            try
            {
                w.ProjectSearch.Text = "달빛";
                Assert.True(w.DropProjectFolders([other]));
                Assert.Equal(Screen.Projects, w.Screen);
                Assert.Equal(other, w.ProjectDetails.Tool);
                Assert.Equal(first, session.RecentProjects[0]);
                Assert.Null(session.ProjectRows().Single(r => r.Folder == other).LastUsed);
                Assert.True(w.DropProjectFolders([third, other, other]));
                Assert.Equal(3, w.ProjectRows.Count);
                Assert.Equal(third, w.ProjectDetails.Tool);
                void SortName() => w.GetVisualDescendants().OfType<Button>()
                    .Single(b => AutomationProperties.GetName(b) == "이름 정렬")
                    .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                SortName();
                Assert.Equal(first, w.ProjectRows.First().Tool);
                SortName();
                Assert.Equal(other, w.ProjectRows.First().Tool);
                Assert.Equal(first, session.RecentProjects[0]);
                w.ProjectRows.Single(r => r.Tool == third).Click("상단에 고정");
                Assert.Equal(third, w.ProjectRows.First().Tool);
                RenderShots.Save(w, "l03-projects");
                w.Width = 820;
                RenderShots.Save(w, "l03-narrow");
                w.ProjectDetails.Click("프로젝트 도구");
                Assert.Equal(third, session.RecentProjects[0]);
                Assert.Equal(Screen.Workbench, w.Screen);
                Assert.Null(session.WorkspaceFolder);
                Assert.Empty(bench.Starter.Started);
            }
            finally { w.Close(); }
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LauncherWaitsForExplicitOpenAndReportsMissingPackage(bool manage)
    {
        using Bench bench = new();
        using TempFolder temp = new();
        var session = bench.Open(new(0, 9, 1));
        var game = session.InstallTemplate(TemplateFixture.Package(temp, "classic")).Package!;
        var project = session.CreateTemplateProject(game, bench.Work, "작업 공간").Project!;
        session.OpenProject(project.Folder);
        HeadlessUi.Run(() =>
        {
            var current = bench.Open(new(0, 9, 1));
            var window = Assert.IsType<MainWindow>(WorkspaceStart.CreateWindow(manage ? ["--manage"] : [], current, null));
            window.WorkbenchExe = Path.Combine(bench.Work,"missing.exe");
            window.Show();
            try
            {
                Assert.Equal(Screen.Projects, window.Screen);
                Assert.Null(current.WorkspaceFolder);
                Assert.Empty(bench.Starter.Started);
                Assert.DoesNotContain("실행 중", Assert.Single(window.ProjectRows).Lines);
                window.ProjectDetails.Click("작업 공간 열기");
                Assert.Contains("작업 공간이 설치되지",window.StatusText);
                Assert.Null(current.WorkspaceFolder);
                Assert.Empty(bench.Starter.Started);
            }
            finally { window.Close(); }
        });
    }

    [Fact]
    public void SelectingAnotherProjectDoesNotMoveTheRunningWorkspace()
    {
        using Bench bench = new();
        using TempFolder temp = new();
        var session = bench.Open(new(0, 9, 1));
        var game = session.InstallTemplate(TemplateFixture.Package(temp, "classic")).Package!;
        var a = session.CreateTemplateProject(game, bench.Work, "가").Project!;
        var b = session.CreateTemplateProject(game, bench.Work, "나").Project!;
        session.OpenProject(b.Folder);
        session.OpenProject(a.Folder);
        bench.Starter.CloseRequested = () => { bench.Starter.ExitsAtOnce = true; return true; };
        HeadlessUi.Run(() =>
        {
            var w = new MainWindow(session, null, false, launcher: true);
            w.Show();
            try
            {
                w.OnKey(Key.Down, KeyModifiers.None);
                Assert.Equal(b.Folder, w.ProjectDetails.Tool);
                w.ProjectSearch.Text = "Classic 1.0.0";
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(2, w.ProjectRows.Count);
                w.ProjectSearch.Text = "";
                Dispatcher.UIThread.RunJobs();
                RenderShots.Save(w, "p06-selected");
                Assert.Equal(a.Folder, session.RecentProjects[0]);
                Assert.Empty(bench.Starter.Started);
                Assert.Null(session.OpenProject(b.Folder).Problem);
                session.ReportWorkbench(new("session",b.ProjectId,"hash",b.Folder,true,"Running",false,false,false));
                w.Navigate(Screen.Projects);
                w.OnKey(Key.Down, KeyModifiers.None);
                Assert.Equal(a.Folder, w.ProjectDetails.Tool);
                RenderShots.Save(w, "p06-running");
                Assert.Equal(b.Folder, session.WorkspaceFolder);
                Assert.NotNull(session.OpenProject(a.Folder).Problem);
                var newPath = Path.Combine(bench.Work, "다른 작품");
                Assert.NotNull(session.NewProject(newPath).Problem);
                Assert.False(Directory.Exists(newPath));
                session.ForgetProject(b.Folder);
                Assert.Equal(b.Folder, session.RecentProjects[0]);
                w.ProjectDetails.Click("작업 공간 열기");
                Assert.Single(w.OwnedWindows).Close(false);
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(b.Folder,session.WorkspaceFolder);
                Assert.Empty(bench.Starter.Started);
            }
            finally { session.ReportWorkbench(null); w.Close(); }
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void StartupWithoutProjectOpensOnlyLauncher(bool manage)
    {
        using Bench bench = new();
        HeadlessUi.Run(() =>
        {
            var window = Assert.IsType<MainWindow>(WorkspaceStart.CreateWindow(manage ? ["--manage"] : [], bench.Open(), null));
            window.Show();
            try
            {
                Assert.Equal(Screen.Projects, window.Screen);
                Assert.Empty(window.ProjectRows);
                Assert.Empty(window.OwnedWindows);
                Assert.Empty(bench.Starter.Started);
                if (!manage) RenderShots.Save(window, "startup-empty");
            }
            finally { window.Close(); }
        });
    }

    [Fact]
    public void StartupHonorsExplicitClassicMode()
    {
        using Bench bench = new();
        HeadlessUi.Run(() =>
        {
            var window = WorkspaceStart.CreateWindow(["--classic"], bench.Open(), null);
            try { Assert.IsType<MainWindow>(window); }
            finally { window.Close(); }
        });
    }
}
