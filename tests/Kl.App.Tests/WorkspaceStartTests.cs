using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Kl.Core.Tests;

namespace Kl.App.Tests;

public sealed partial class ProjectWindowTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LauncherWaitsForExplicitOpenAndReportsMissingPackage(bool manage)
    {
        using Bench bench = new();
        var session = bench.Open();
        await bench.InstallAsync(session, Player, "Player");
        Bundle(bench, "0.1.0", "day");
        Assert.Null(session.OpenSample().Problem);
        HeadlessUi.Run(() =>
        {
            var current = bench.Open();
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
                RenderShots.Save(w, "p06-selected");
                Assert.Equal(a.Folder, session.RecentProjects[0]);
                Assert.Empty(bench.Starter.Started);
                Assert.Null(session.OpenProject(b.Folder).Problem);
                session.ReportWorkbench(new("session",b.Folder,true,"Running",false,false,false));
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
