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
    public async Task LauncherWaitsForExplicitOpenAndReusesWorkspace(bool manage)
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
            window.Show();
            try
            {
                Assert.Equal(Screen.Projects, window.Screen);
                Assert.Null(current.WorkspaceFolder);
                Assert.Empty(bench.Starter.Started);
                Assert.DoesNotContain("실행 중", Assert.Single(window.ProjectRows).Lines);
                window.ProjectDetails.Click("작업 공간 열기");
                var bar = Assert.IsType<CompanionWindow>(window.WorkspaceWindow);
                Assert.Same(window, bar.Manager);
                Assert.Equal(bench.Paths.SampleProject, current.WorkspaceFolder);
                Assert.Contains("실행 중", Assert.Single(window.ProjectRows).Lines);
                Assert.Equal(["--project", bench.Paths.SampleProject], Assert.Single(bench.Starter.Arguments));
                CheckTemplate(bar, "정통 비주얼 노벨", Look.Ok, managerLabel: "런처");
                ClickBar(bar, "런처");
                window.ProjectRows.Single().Open();
                Assert.Same(bar, window.WorkspaceWindow);
                Assert.Single(bench.Starter.Started);
                window.Close();
                Assert.True(window.IsVisible);
                bar.Close();
                Assert.True(window.IsVisible);
                Assert.Null(window.WorkspaceWindow);
                Assert.Null(current.WorkspaceFolder);
                Assert.DoesNotContain("실행 중", Assert.Single(window.ProjectRows).Lines);
            }
            finally { window.WorkspaceWindow?.Close(); window.Close(); }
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
                Assert.True(w.OnKey(Key.Enter, KeyModifiers.None));
                var bar = Assert.IsType<CompanionWindow>(w.WorkspaceWindow);
                Assert.Equal(b.Folder, session.WorkspaceFolder);
                ClickBar(bar, "런처");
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
                Assert.Same(bar, w.WorkspaceWindow);
                Assert.Single(bench.Starter.Started);
                w.ProjectDetails.Click("작업 공간 열기");
                Assert.Single(w.OwnedWindows).Close(true);
                WaitFor(() => session.WorkspaceFolder == a.Folder);
                Assert.False(bar.IsVisible);
                Assert.NotSame(bar, w.WorkspaceWindow);
                Assert.Equal(2, bench.Starter.Started.Count);
            }
            finally { w.WorkspaceWindow?.Close(); w.Close(); }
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
                Assert.Null(window.WorkspaceWindow);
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
