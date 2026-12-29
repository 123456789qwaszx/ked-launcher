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
    public void SameTitleAfterRestartCanBeDistinguishedById()
    {
        using Bench bench = new();
        var session = bench.Open();
        var ids = new List<string>();
        foreach (var name in new[] { "A", "B" })
        {
            string file = Path.Combine(bench.Work, name + ".vnproject.json");
            File.WriteAllText(file, $$"""{"files":[],"name":"{{name}}"}""");
            ids.Add(session.ImportContent(new(file, "원고", "여름 바다")).Item!.Id[..8]);
        }
        HeadlessUi.Run(() =>
        {
            var window = new MainWindow(bench.Open(), null, false);
            window.Show();
            try
            {
                window.Navigate(Screen.Library);
                window.LibrarySearch.Text = "여름 바다";
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(2, window.LibraryRows.Count);
                window.LibrarySearch.Text = ids[0];
                Dispatcher.UIThread.RunJobs();
                Assert.Contains(Assert.Single(window.LibraryRows).Lines, s => s.Contains(ids[0]));
                window.LibraryHead.Click("보관함에서 조합…");
                Assert.Equal(2, window.AssemblyRows.Count);
                foreach (var id in ids)
                    Assert.Single(window.AssemblyRows, row => row.Lines.Any(s => s.Contains(id)));
            }
            finally { window.Close(); }
        });
    }

    [Fact]
    public void StoryTitleSearchRenameAndAssembly()
    {
        using Bench bench = new();
        var session = bench.Open();
        string file = Path.Combine(bench.Work, "a.vnproject.json");
        File.WriteAllText(file, """{"files":[]}""");
        Assert.Null(session.ImportContent(new(file, "원고", "여름의 잔향")).Problem);
        HeadlessUi.Run(() =>
        {
            var window = new MainWindow(session, null, false);
            window.Show();
            try
            {
                window.Navigate(Screen.Library);
                window.LibrarySearch.Text = "겨울";
                Dispatcher.UIThread.RunJobs();
                Assert.Empty(window.LibraryRows);
                window.LibrarySearch.Text = "잔향";
                Dispatcher.UIThread.RunJobs();
                var row = Assert.Single(window.LibraryRows);
                var title = window.GetVisualDescendants().OfType<TextBox>().Single(t => t.PlaceholderText == "원고 표시 이름");
                title.Text = "겨울 바다";
                row.Click("표시 이름 저장");
                HeadlessUi.Pump(window.LibraryTask);
                Assert.Contains("겨울 바다", Assert.Single(window.LibraryRows).Lines);
                window.LibraryHead.Click("보관함에서 조합…");
                Assert.Contains(Assert.Single(window.AssemblyRows).Lines, line => line.Contains("겨울 바다"));
            }
            finally { window.Close(); }
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void 검사와_배포가_한_창에서_선택한_작품을_유지한다(bool manuscript)
    {
        using Bench bench = new();
        var session = bench.Open();
        var root = FakeProject.Make(bench.Work, "sample", "별이 오는 밤");
        var folder = FakeProject.AddStory(root, "night", manuscript: manuscript, game: !manuscript);
        if (manuscript)
            File.WriteAllText(Path.Combine(folder, KedProject.ManuscriptFile), """
                {"speakers":[],"chapters":[{"chapterId":"night","episodes":[{"sceneId":"학교"}]}]}
                """);
        session.OpenProject(root);
        HeadlessUi.Run(() =>
        {
            var window = new MainWindow(session, null, false);
            window.Show();
            try
            {
                Assert.DoesNotContain("내보내기…", window.ProjectDetails.Buttons);
                Assert.DoesNotContain("프로젝트 검사", window.ProjectDetails.Buttons);
                window.ProjectDetails.Click("검사 및 배포…");
                var dialog = Assert.IsType<DistributionDialog>(window.Distribution);
                HeadlessUi.Pump(dialog.Operation);
                if (manuscript)
                {
                    Assert.Contains("별이 오는 밤", dialog.ProjectActions.Lines);
                    dialog.ProjectActions.Click("Windows ZIP 배포…");
                    HeadlessUi.Pump(dialog.Operation);
                }
                else Assert.Contains(dialog.Actions.Lines, line => line.Contains("원고가 없어"));
                Assert.Same(dialog, Assert.Single(window.OwnedWindows));
                Assert.False(dialog.Confirm.IsEnabled);
                Assert.False(dialog.Actions.IsEnabled("ZIP 저장 위치…"));
                if (manuscript)
                {
                    dialog.GetVisualDescendants().OfType<TextBox>().Single(t => t.Name == "ExportTitle").Text = "별빛";
                    dialog.Actions.Click("프로젝트 검사");
                    HeadlessUi.Pump(dialog.Operation);
                    dialog.ProjectActions.Click("Windows ZIP 배포…");
                    HeadlessUi.Pump(dialog.Operation);
                    Assert.Same(dialog, Assert.Single(window.OwnedWindows));
                    Assert.Equal("별빛", dialog.Draft.Title);
                    Assert.False(dialog.Confirm.IsChecked);
                    RenderShots.Save(dialog, "l07-blocked");
                }
                dialog.Close();
                Assert.Equal(Screen.Projects, window.Screen);
            }
            finally { window.Close(); }
        });
    }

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
                Assert.Contains("소재 폴더", window.Nav.Buttons);
                Assert.DoesNotContain("보관함", window.Nav.Buttons);
                Assert.DoesNotContain("도구", window.Nav.Buttons);
                window.Nav.Click("템플릿");
                Assert.Equal(Screen.Templates, window.Screen);
                Assert.DoesNotContain("템플릿 가져오기…", window.TemplateHead.Buttons);
                window.Navigate(Screen.Projects);
                Assert.Equal(dest, window.ProjectDetails.Tool);
                Assert.True(window.OnKey(Key.Down, KeyModifiers.None));
                Assert.Equal(src, window.ProjectDetails.Tool);
                Assert.Contains("작업 공간 열기", window.ProjectDetails.Buttons);
                Assert.Equal(dest, session.Project()!.Project!.Folder);
                window.OnKey(Key.Up, KeyModifiers.None);
                window.ProjectDetails.Click("프로젝트 리소스");
                HeadlessUi.Pump(window.LoadingResources);
                window.ResourceHead.Click("내 자료");
                Press(window, "보관함 열기");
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
                Assert.Equal(Screen.ProjectResources, window.Screen);
                window.ResourceHead.Click("프로젝트 목록");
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
        FakeProject.AddStory(root, "first", staging: true, game: true);
        session.OpenProject(root);
        Fake.Release(bench.Source, Writer, "1.0.0", name: "Story Director");
        HeadlessUi.Run(() =>
        {
            var window = new MainWindow(session, null, false);
            window.Show();
            try
            {
                Assert.False(session.AutoInstallEditors);
                window.HandleInspectionAction(session.Workbench()!, "시나리오 편집");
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
                window.Navigate(Screen.Projects);
                window.HandleInspectionAction(session.Workbench()!, "시나리오 편집");
                WaitFor(() => session.HasInstalledTools);
                Assert.Equal(Screen.Projects, window.Screen);
                Assert.Empty(bench.Starter.Started);
                Fake.Release(bench.Source, Writer, "2.0.0", name: "Story Director");
                HeadlessUi.Pump(session.RefreshAsync(default));
                window.HandleInspectionAction(session.Workbench()!, "시나리오 편집");
                Assert.Empty(bench.Starter.Started);
                Assert.Equal("1.0.0", session.Cards().Single(c => c.Tool == Writer).Picked.ToString());
                Assert.Single(session.Cards().Single(c => c.Tool == Writer).InstalledVersions);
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
            var window = new MainWindow(bench.Open(),null,false);
            bool requested = false;
            window.ShowWorkspaceSettings = () => requested = true;
            window.Show();
            try
            {
                window.Nav.Click("설정");
                window.SettingsHead.Click("작업 공간 설정…");
                Assert.True(requested);
                window.Navigate(Screen.Tools);
                HeadlessUi.Pump(window.RefreshAsync());
                window.Nav.Click("설정");
                window.SettingsHead.Click("돌아가기");
                Assert.Equal(Screen.Projects, window.Screen);
                Assert.Empty(bench.Starter.Started);
            }
            finally { window.Close(); }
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
                dialog.GetVisualDescendants().OfType<RadioButton>().Single(r => r.Content is "현재 작품").IsChecked = true;
                Press(dialog, "이 작품에 복사");
                HeadlessUi.Pump(window.LibraryTask);
                Assert.Empty(window.OwnedWindows);
                Assert.Equal(File.ReadAllText(file), File.ReadAllText(Path.Combine(project, "story", "project.vnproject.json")));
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
        int count = 0;
        bench.Starter.CloseRequested = () => { count++; bench.Starter.ExitsAtOnce = true; return true; };
        HeadlessUi.Run(() =>
        {
            session.EnterGame();
            var manager = new MainWindow(session,null,false) { WorkbenchExe = Path.Combine(bench.Work,"missing.exe") };
            manager.Show();
            try
            {

                manager.Navigate(Screen.Projects);
                manager.OnKey(Key.Down, KeyModifiers.None);
                manager.ProjectDetails.Click("작업 공간 열기");
                Assert.Single(manager.OwnedWindows).Close(false);
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(0, count);
                Assert.Equal(project.Folder, session.Project()!.Project!.Folder);
                manager.ProjectDetails.Click("작업 공간 열기");
                Assert.Single(manager.OwnedWindows).Close(true);
                WaitFor(() => session.Project()?.Project?.Folder == next.Folder);
                Assert.Equal(1, count);
            }
            finally { manager.Close(); }
        });
    }

    private static void WaitFor(Func<bool> ready)
    {
        for (int i = 0; i < 200 && !ready(); i++) HeadlessUi.Pump(Task.Delay(20));
        Assert.True(ready());
    }
}
