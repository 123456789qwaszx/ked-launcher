using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Kl.Core;
using Kl.Core.Tests;

namespace Kl.App.Tests;

public sealed partial class ProjectWindowTests
{
    [Fact]
    public void 작품_선택과_가져올_곳은_작업_대상을_바꾸지_않는다()
    {
        using Bench bench = new();
        var session = bench.Open();
        var src = FakeProject.Make(bench.Work, "source", "별이 오는 밤");
        var dest = FakeProject.Make(bench.Work, "dest", "밤의 방송실");
        var folder = Directory.CreateDirectory(Path.Combine(src, "assets", "backgrounds"));
        File.WriteAllText(Path.Combine(folder.FullName, "sky.png"), "sky");
        session.OpenProject(src);
        session.OpenProject(dest);
        HeadlessUi.Run(() =>
        {
            var window = new MainWindow(session, null, false);
            window.Show();
            try
            {
                Assert.DoesNotContain("보관함", window.Nav.Buttons);
                Assert.DoesNotContain("도구", window.Nav.Buttons);
                window.Nav.Click("템플릿");
                Assert.Equal(Screen.Templates, window.Screen);
                Assert.DoesNotContain("템플릿 가져오기…", window.TemplateHead.Buttons);
                window.Navigate(Screen.Projects);
                Assert.Equal(dest, window.ProjectDetails.Tool);
                Assert.True(window.OnKey(Key.Down, KeyModifiers.None));
                Assert.Equal(src, window.ProjectDetails.Tool);
                Assert.Contains("이 프로젝트 열기", window.ProjectDetails.Buttons);
                Assert.Equal(dest, session.Project()!.Project!.Folder);
                window.OnKey(Key.Up, KeyModifiers.None);
                window.ProjectDetails.Click("자료 가져오기…");
                window.LibraryHead.Click("별이 오는 밤");
                var row = Assert.Single(window.LibraryRows);
                row.Open();
                row.Open();
                Assert.Contains("보관함에 담기", row.Buttons);
                row.Click("이 작품에 복사");
                HeadlessUi.Pump(window.LibraryTask);
                Assert.Equal("sky", File.ReadAllText(Path.Combine(dest, "assets", "backgrounds", "sky.png")));
                Assert.Empty(session.LibraryContents().Items);
                Assert.Equal(new[] { dest, src }, session.RecentProjects);
                Assert.False(Assert.Single(window.LibraryRows).IsEnabled("같은 이름 있음"));
                window.LibraryHead.Click("돌아가기");
                Assert.Equal(Screen.Projects, window.Screen);
                Assert.Equal(dest, window.ProjectDetails.Tool);
            }
            finally { window.Close(); }
        });
    }

    [Fact]
    public void 최초_설치는_취소할_수_있고_자동_설치는_기존_버전을_바꾸지_않는다()
    {
        using Bench bench = new();
        var session = bench.Open();
        var root = FakeProject.Make(bench.Work, "work");
        session.OpenProject(root);
        Fake.Release(bench.Source, Assets, "1.0.0", name: "Story Assets");
        HeadlessUi.Run(() =>
        {
            var window = new MainWindow(session, null, false);
            window.Show();
            try
            {
                Assert.False(session.AutoInstallEditors);
                window.ToolRow.Click("에셋 관리");
                WaitFor(() => window.OwnedWindows.Any(w => w.Title == "편집기 설치"));
                var dialog = Assert.Single(window.OwnedWindows);
                Assert.NotNull(FindButton(dialog, "설치 후 열기"));
                dialog.Close(false);
                Dispatcher.UIThread.RunJobs();
                Assert.Empty(bench.Starter.Started);
                Assert.False(session.HasInstalledTools);
                window.Nav.Click("설정");
                window.SettingsHead.Click("도구 관리…");
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                var option = window.GetVisualDescendants().OfType<CheckBox>().Single(c => Equals(c.Content, "처음 사용하는 편집기 자동 설치"));
                option.IsChecked = true;
                Assert.True(bench.Open().AutoInstallEditors);
                window.Navigate(Screen.Workbench);
                window.ToolRow.Click("에셋 관리");
                WaitFor(() => bench.Starter.Started.Count == 1);
                Assert.Equal(Screen.Workbench, window.Screen);
                Assert.Equal(root, Assert.Single(bench.Starter.Arguments[0]));
                Fake.Release(bench.Source, Assets, "2.0.0", name: "Story Assets");
                HeadlessUi.Pump(session.RefreshAsync(default));
                window.ToolRow.Click("에셋 관리");
                Assert.Equal(2, bench.Starter.Started.Count);
                Assert.Equal("1.0.0", session.Cards().Single(c => c.Tool == Assets).Picked.ToString());
                Assert.Single(session.Cards().Single(c => c.Tool == Assets).InstalledVersions);
            }
            finally { window.Close(); }
        });
    }

    [Fact]
    public void 작업_공간_설정에서_도구_관리를_열고_프로젝트로_돌아온다()
    {
        using Bench bench = new();
        HeadlessUi.Run(() =>
        {
            var bar = new CompanionWindow(bench.Open(), manage: true, refreshManager: true);
            bar.Show();
            try
            {
                var window = bar.Manager!;
                window.Navigate(Screen.Projects);
                window.Nav.Click("설정");
                window.SettingsHead.Click("작업 공간 설정…");
                WaitFor(() => bar.SettingsWindow is { IsVisible: true });
                Press(bar.SettingsWindow!, "도구 관리…");
                WaitFor(() => bar.SettingsWindow == null && window.Screen == Screen.Tools);
                Assert.Same(window, bar.Manager);
                HeadlessUi.Pump(window.RefreshAsync());
                window.Nav.Click("설정");
                window.SettingsHead.Click("돌아가기");
                Assert.Equal(Screen.Projects, window.Screen);
                Assert.Empty(bench.Starter.Started);
            }
            finally { bar.SettingsWindow?.Close(); bar.Close(); }
        });
    }

    [Fact]
    public void 워크스페이스_리소스는_관리창_없이_설치하고_열_수_있다()
    {
        using Bench bench = new();
        var session = bench.Open();
        var root = FakeProject.Make(bench.Work, "work");
        session.OpenProject(root);
        Fake.Release(bench.Source, Assets, "1.0.0", name: "Story Assets");
        bench.Starter.ExitsAtOnce = true;
        HeadlessUi.Run(() =>
        {
            var bar = new CompanionWindow(session, manage: true);
            bar.Show();
            try
            {
                bar.Manager!.Close();
                ClickBar(bar, "리소스");
                WaitFor(() => bar.OwnedWindows.Any(w => w.Title == "편집기 설치"));
                Assert.Null(bar.Manager);
                Assert.Empty(bench.Starter.Started);
                Assert.Single(bar.OwnedWindows).Close(true);
                WaitFor(() => bench.Starter.Started.Count > 0);
                Assert.Equal(root, Assert.Single(bench.Starter.Arguments[0]));
                Assert.Null(bar.Manager);
                Assert.Single(session.Cards(), c => c.Picked != null);
            }
            finally { bar.Close(); }
        });
    }

    [Fact]
    public void 파일은_보관함에_등록하지_않고_바로_복사한다()
    {
        using Bench bench = new();
        var session = bench.Open();
        var project = FakeProject.Make(bench.Work, "target");
        session.OpenProject(project);
        string file = Path.Combine(bench.Work, "rain.vnproject.json");
        File.WriteAllText(file, """{"files":[]}""");
        HeadlessUi.Run(() =>
        {
            var window = new MainWindow(session, null, false);
            window.Show();
            try
            {
                OpenMaterials(window);
                window.OpenRegistration(file);
                Dispatcher.UIThread.RunJobs();
                var dialog = Assert.IsType<ContentRegistration>(Assert.Single(window.OwnedWindows));
                Press(dialog, "이 작품에 복사");
                HeadlessUi.Pump(window.LibraryTask);
                Assert.Empty(window.OwnedWindows);
                Assert.True(File.Exists(Path.Combine(project, "stories", "rain", "rain.vnproject.json")));
                Assert.Empty(session.LibraryContents().Items);
                Assert.True(File.Exists(file));
            }
            finally { window.Close(); }
        });
    }

    [Fact]
    public void 관리창은_확인_후_직접_실행한_게임만_종료하고_프로젝트를_전환한다()
    {
        using Bench bench = new();
        using TempFolder temp = new();
        var session = bench.Open(new(0, 9, 1));
        var game = session.InstallTemplate(TemplateFixture.Package(temp, "classic")).Package!;
        var next = session.CreateTemplateProject(game, bench.Work, "다른 작품").Project!;
        var project = session.CreateTemplateProject(game, bench.Work, "작업 중인 작품").Project!;
        session.OpenProject(next.Folder);
        session.OpenProject(project.Folder);
        session.SelectStory(project.Folder, game.Manifest.Story);
        int count = 0;
        bench.Starter.CloseRequested = () => { count++; bench.Starter.ExitsAtOnce = true; return true; };
        HeadlessUi.Run(() =>
        {
            var bar = new CompanionWindow(session);
            bar.Show();
            try
            {
                ClickBar(bar, "게임 구성");
                var manager = bar.Manager!;
                manager.Navigate(Screen.Projects);
                manager.OnKey(Key.Down, KeyModifiers.None);
                manager.ProjectDetails.Click("이 프로젝트 열기");
                Assert.Single(manager.OwnedWindows).Close(false);
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(0, count);
                Assert.Equal(project.Folder, session.Project()!.Project!.Folder);
                manager.ProjectDetails.Click("이 프로젝트 열기");
                Assert.Single(manager.OwnedWindows).Close(true);
                WaitFor(() => session.Project()?.Project?.Folder == next.Folder);
                Assert.Equal(1, count);
            }
            finally { bar.Close(); }
        });
    }

    private static void WaitFor(Func<bool> ready)
    {
        for (int i = 0; i < 200 && !ready(); i++) HeadlessUi.Pump(Task.Delay(20));
        Assert.True(ready());
    }
}
