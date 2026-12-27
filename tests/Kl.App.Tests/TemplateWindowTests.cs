using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Kl.Core;
using Kl.Core.Tests;

namespace Kl.App.Tests;

public sealed partial class ProjectWindowTests
{
    [Theory]
    [InlineData("classic", false)]
    [InlineData("cycle", true)]
    public void TemplatesFromConfigurationImportAndOpenAnIndependentCopy(string game, bool sample)
    {
        using Bench bench = new();
        using TempFolder temp = new();
        string path = TemplateFixture.Package(temp, game);
        var session = new LauncherSession(bench.Paths, new ToolsFile("owner", [Fake.Tool]),
            new FolderReleaseSource(bench.Source), bench.Starter, new(0, 8, 2));
        HeadlessUi.Run(() =>
        {
            var manager = new MainWindow(session,null,false);
            manager.Show();
            try
            {


                manager.ProjectsHead.Click("새 프로젝트");
                ClickTemplate(manager.Templates!, "템플릿 둘러보기");
                manager.ManageTemplates(install: true);
                var dialog = Assert.IsType<TemplateWindow>(manager.Templates);
                HeadlessUi.Pump(dialog.Import(path));
                Assert.Empty(bench.Starter.Started);
                Assert.Null(session.Project());
                Dispatcher.UIThread.RunJobs();
                Assert.Null(manager.Templates);
                Assert.Contains("추가됨", manager.TemplateHead.Lines);
                RenderShots.Save(manager, "detail-" + game);
                manager.TemplateHead.Click("이 템플릿으로 만들기…");
                dialog = Assert.IsType<TemplateWindow>(manager.Templates);
                dialog.Width = sample ? 420 : 640;
                Dispatcher.UIThread.RunJobs();
                Dispatcher.UIThread.RunJobs();
                string title = sample ? "오늘의 선택" : "여름의 끝";
                var fields = dialog.GetVisualDescendants().OfType<TextBox>();
                var name = fields.Single(b => b.Name == "WorkName");
                Assert.True(name.IsFocused);
                name.Text = title;
                string parent = Directory.CreateDirectory(Path.Combine(bench.Work, "내 작품 모음")).FullName;
                fields.Single(b => b.Name == "ParentFolder").Text = parent;
                Assert.Equal(parent, fields.Single(b => b.Name == "ParentFolder").Text);
                HeadlessUi.Pump(Task.Delay(80));
                RenderShots.Save(dialog, sample ? "templates-narrow" : "templates");
                if (sample) dialog.GetVisualDescendants().OfType<RadioButton>().Single(r => r.Name == "UseSample").IsChecked = true;
                ClickTemplate(dialog, "만들기만");
                for (int i = 0; i < 100 && manager.Templates != null; i++) HeadlessUi.Pump(Task.Delay(30));
                Assert.Null(manager.Templates);
                Assert.Equal(title, session.Project()!.Project!.Name);
                Assert.Equal(Path.Combine(parent, title), session.Project()!.Project!.Folder);
                Assert.Equal(Path.Combine(parent, title, "story"), session.Workbench()!.Current!.Folder);
                Assert.Equal("ked-template-" + game, session.Project()!.Project!.Template.Id);
                Assert.Contains("템플릿 변경…", manager.ProjectDetails.Buttons);
                Assert.DoesNotContain("Player 템플릿", manager.ProjectDetails.Buttons);
                Assert.True(manager.ProjectDetails.IsEnabled("작업 공간 열기"));
                Assert.Empty(bench.Starter.Arguments);
                HeadlessUi.Pump(Task.Delay(350));
                RenderShots.Save(manager, "work-" + game);
                bench.Starter.ExitsAtOnce = true;
                Assert.False(File.Exists(Path.Combine(parent, title, "player-request.json")));
            }
            finally { manager.Templates?.Close(); manager.Close(); }
        });
    }

    [Fact]
    public void CreateAndOpenKeepsCopyForRetryAfterConflictAndMissingWorkbench()
    {
        using Bench bench = new();
        using TempFolder temp = new();
        var session = bench.Open(new(0, 9, 1));
        Assert.Null(session.InstallTemplate(TemplateFixture.Package(temp, "classic")).Problem);
        HeadlessUi.Run(() =>
        {
            var w = new MainWindow(session, null, false) { WorkbenchExe = Path.Combine(temp.Root, "missing.exe") };
            w.Show();
            try
            {
                w.ProjectsHead.Click("새 프로젝트");
                var form = Assert.IsType<TemplateWindow>(w.Templates);
                var fields = form.GetVisualDescendants().OfType<TextBox>();
                var name = fields.Single(t => t.Name == "WorkName");
                fields.Single(t => t.Name == "ParentFolder").Text = bench.Work;
                Assert.True(TemplateButton(form, "시작 자료로 시작") is RadioButton { IsChecked: true });
                var button = TemplateButton(form, "만들고 열기");
                Assert.True(button.IsDefault);
                name.Text = "기존";
                string original = Path.Combine(Directory.CreateDirectory(Path.Combine(bench.Work, name.Text)).FullName, "keep");
                File.WriteAllText(original, "원본");
                ClickTemplate(form, "만들고 열기");
                for (int i = 0; i < 100 && !button.IsEnabled; i++) HeadlessUi.Pump(Task.Delay(30));
                Assert.Same(form, w.Templates);
                Assert.Equal("원본", File.ReadAllText(original));
                Assert.Empty(session.RecentProjects);
                Assert.Contains(form.GetVisualDescendants().OfType<TextBlock>(), t => t.Text?.Contains("만들 수 없습니다") == true);
                name.Text = "여름 방송";
                ((RadioButton)TemplateButton(form, "견본으로 시작")).IsChecked = true;
                HeadlessUi.Pump(Task.Delay(100));
                RenderShots.Save(form, "r05-sample");
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.False(TemplateButton(form, "만들기만").IsEnabled);
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                for (int i = 0; i < 120 && w.Templates != null; i++) HeadlessUi.Pump(Task.Delay(30));
                Assert.Null(w.Templates);
                Assert.Equal(Path.Combine(bench.Work, "여름 방송"), Assert.Single(session.RecentProjects));
                Assert.Equal(session.RecentProjects.Single(), w.ProjectDetails.Tool);
                Assert.Contains("작품을 만들었지만", w.StatusText);
                Assert.Null(session.WorkspaceFolder);
                Assert.True(w.ProjectDetails.IsEnabled("작업 공간 열기"));
                RenderShots.Save(w, "r05-retry");
                w.ProjectDetails.Click("작업 공간 열기");
                Assert.Single(session.RecentProjects);
                Assert.Null(session.WorkspaceFolder);
                string current = session.RecentProjects.Single();
                Assert.True(session.TryAttachWorkspace(current));
                w.ProjectsHead.Click("새 프로젝트");
                var blocked = Assert.IsType<TemplateWindow>(w.Templates);
                var inputs = blocked.GetVisualDescendants().OfType<TextBox>();
                inputs.Single(t => t.Name == "WorkName").Text = "다른 작품";
                inputs.Single(t => t.Name == "ParentFolder").Text = bench.Work;
                ClickTemplate(blocked, "만들고 열기");
                Assert.Same(blocked, w.Templates);
                Assert.False(Directory.Exists(Path.Combine(bench.Work, "다른 작품")));
                Assert.Equal(current, session.WorkspaceFolder);
                Assert.Equal(current, Assert.Single(session.RecentProjects));
                EscapeTemplate(blocked);
                session.DetachWorkspace();
            }
            finally { w.Templates?.Close(); w.Close(); }
        });
    }

    private static ComboBox ProjectPicker(Window window, string name = "ProjectTemplate") =>
        window.GetVisualDescendants().OfType<ComboBox>().Single(b => b.Name == name);

    private static Button TemplateButton(Window window, string name) => window.GetVisualDescendants().OfType<Button>()
        .Single(b => b.Content as string == name);

    private static void ClickTemplate(Window window, string name)
    {
        var button = TemplateButton(window, name);
        Assert.True(button.IsEffectivelyEnabled);
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
    }

    private static void EscapeTemplate(Window window)
    {
        window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        if (window.IsVisible) window.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        Dispatcher.UIThread.RunJobs();
    }

    [Fact]
    public void NewProjectUsesChosenReleaseAndReturnsToSelectionWithoutLaunching()
    {
        using Bench bench = new();
        using TempFolder temp = new();
        var session = bench.Open(new(0, 9, 1));
        var source = TemplateFixture.Package(temp, "classic");
        TemplateFixture.EnableEditor(source);
        var game = session.InstallTemplate(source).Package!;
        var item = session.CreateUserTemplate(game, "푸른 여름");
        var first = session.PublishTemplate(item);
        session.PublishTemplate(item);
        session.CreateUserTemplate(game, "아직 편집 중");
        HeadlessUi.Run(() =>
        {
            var w = new MainWindow(session, null, false);
            w.Show();
            try
            {
                w.ProjectSearch.Text = "다른 작품";
                Assert.True(w.OnKey(Key.N, KeyModifiers.Control));
                var form = Assert.IsType<TemplateWindow>(w.Templates);
                Assert.Single(w.OwnedWindows);
                var picker = ProjectPicker(form);
                Assert.Equal(2, picker.ItemCount);
                picker.SelectedIndex = 1;
                var version = ProjectPicker(form, "ProjectVersion");
                Assert.Equal("v2", version.SelectedItem);
                version.SelectedIndex = 1;
                Assert.Equal("v1", version.SelectedItem);
                var fields = form.GetVisualDescendants().OfType<TextBox>();
                fields.Single(t => t.Name == "WorkName").Text = "여름의 끝";
                fields.Single(t => t.Name == "ParentFolder").Text = bench.Work;
                RenderShots.Save(form, "l04-release");
                ClickTemplate(form, "만들기만");
                for (int i = 0; i < 100 && w.Templates != null; i++) HeadlessUi.Pump(Task.Delay(30));
                Assert.Null(w.Templates);
                var folder = Path.Combine(bench.Work, "여름의 끝");
                Assert.Equal(first, LauncherSession.SelectedLayout(folder));
                Assert.Equal(Screen.Projects, w.Screen);
                Assert.Equal(folder, w.ProjectDetails.Tool);
                Assert.Equal(folder, Assert.Single(w.ProjectRows).Tool);
                Assert.Contains("만들었습니다", w.StatusText);
                Assert.Null(session.WorkspaceFolder);
                Assert.Empty(bench.Starter.Started);
                RenderShots.Save(w, "l04-created");
            }
            finally { w.Templates?.Close(); w.Close(); }
        });
    }

    [Fact]
    public void TemplateSampleEntryNeedsNoLegacyPlayerAndNeverAutostarts()
    {
        using Bench bench = new();
        using TempFolder temp = new();
        var session = new LauncherSession(bench.Paths, new ToolsFile("owner", [Fake.Tool]),
            new FolderReleaseSource(bench.Source), bench.Starter, new(0, 8, 2));
        Assert.Null(session.InstallTemplate(TemplateFixture.Package(temp, "cycle")).Problem);
        HeadlessUi.Run(() =>
        {
            var manager = new MainWindow(session,null,false);
            manager.Show();
            try
            {

                Assert.DoesNotContain("견본 열기", manager.ProjectsHead.Buttons);
                manager.ProjectsHead.Click("새 프로젝트");
                Assert.Equal("Cycle", ProjectPicker(manager.Templates!).SelectedItem);
                Dispatcher.UIThread.RunJobs();
                var dialog = Assert.IsType<TemplateWindow>(manager.Templates);
                Assert.Empty(bench.Starter.Started);
                ClickTemplate(dialog, "만들기만");
                Assert.True(dialog.GetVisualDescendants().OfType<TextBox>().Single(b => b.Name == "WorkName").IsFocused);
                EscapeTemplate(dialog);
                Assert.Equal(Screen.Projects, manager.Screen);
                Assert.Null(manager.Templates);
                Assert.Null(session.Project());
                Assert.Empty(bench.Starter.Started);
            }
            finally { manager.Templates?.Close(); manager.Close(); }
        });
    }

    [Fact]
    public void TemplateRecoveryChecksPinnedManifestAndNeverResetsToLegacy()
    {
        using Bench bench = new();
        using TempFolder temp = new();
        string path = TemplateFixture.Package(temp, "cycle");
        string other = TemplateFixture.Package(temp, "classic");
        var session = new LauncherSession(bench.Paths, new ToolsFile("owner", [Fake.Tool]),
            new FolderReleaseSource(bench.Source), bench.Starter, new(0, 8, 2));
        var game = session.InstallTemplate(path).Package!;
        var project = session.CreateTemplateProject(game, bench.Work, "우리의 여름").Project!;
        session.OpenProject(project.Folder);
        var pin = session.SelectedPlayer(project).Binding!;
        Assert.Null(session.RemoveTemplate(pin.TemplateId, pin.Version));
        HeadlessUi.Run(() =>
        {
            var manager = new MainWindow(session,null,false);
            manager.Show();
            try
            {

                Assert.DoesNotContain("게임 열기", manager.ProjectDetails.Buttons);
                manager.ProjectDetails.Click("설치 복구…");
                var dialog = Assert.IsType<TemplateWindow>(manager.Templates);
                dialog.Width = 420;
                HeadlessUi.Pump(Task.Delay(60));
                Assert.True(TemplateButton(dialog, "폴더로 복구").IsFocused);
                RenderShots.Save(dialog, "template-repair");
                HeadlessUi.Pump(dialog.Import(other));
                Assert.Empty(session.TemplateList());
                Assert.Equal(pin, session.SelectedPlayer(project).Binding);
                Assert.NotNull(session.SelectedPlayer(project).Problem);
                HeadlessUi.Pump(dialog.Import(path));
                Assert.Equal(pin, session.SelectedPlayer(project).Binding);
                Assert.Null(session.SelectedPlayer(project).Problem);
                ClickTemplate(dialog, "닫기");
                Assert.True(manager.ProjectDetails.IsEnabled("작업 공간 열기"));
                Assert.DoesNotContain("비교 재생", manager.ProjectDetails.Buttons);
                File.Delete(Path.Combine(bench.Paths.Root, "templates", pin.TemplateId, pin.Version, "Player", "KedPlayer.exe"));
                manager.Close();
                manager = new MainWindow(session,null,false);
                manager.Show();
                Assert.DoesNotContain("Player 템플릿", manager.ProjectDetails.Buttons);
                manager.ProjectDetails.Click("설치 복구…");
                dialog = Assert.IsType<TemplateWindow>(manager.Templates);
                Assert.Contains(dialog.GetVisualDescendants().OfType<TextBlock>(), b => b.Text?.Contains("지문") == true);
                HeadlessUi.Pump(dialog.Import(path));
                Assert.Null(session.SelectedPlayer(project).Problem);
                Assert.Equal(pin, session.SelectedPlayer(project).Binding);
                Assert.DoesNotContain(dialog.GetVisualDescendants().OfType<Button>(), b => b.Content is "기존 Player로 만들기" or "견본 플레이");
                Assert.Empty(bench.Starter.Started);
            }
            finally { manager.Templates?.Close(); manager.Close(); }
        });
    }

    [Fact]
    public void TemplateVersionChangeRequiresConfirmationAndSampleKeepsTheCurrentWork()
    {
        using Bench bench = new();
        using TempFolder temp = new();
        string path = TemplateFixture.Package(temp, "classic");
        var session = new LauncherSession(bench.Paths, new ToolsFile("owner", [Fake.Tool]),
            new FolderReleaseSource(bench.Source), bench.Starter, new(0, 8, 2));
        var game = session.InstallTemplate(path).Package!;
        var project = session.CreateTemplateProject(game, bench.Work, "여행 일지").Project!;
        session.OpenProject(project.Folder);
        var pin = session.SelectedPlayer(project).Binding!;
        string manifest = Path.Combine(path, "ked-template.json");
        File.WriteAllText(manifest, File.ReadAllText(manifest).Replace("1.0.0", "1.1.0"));
        var next = session.InstallTemplate(path).Package!;
        Assert.Null(session.InstallTemplate(TemplateFixture.Package(temp, "cycle")).Problem);
        HeadlessUi.Run(() =>
        {
            var manager = new MainWindow(session,null,false);
            manager.Show();
            try
            {

                manager.ProjectDetails.Click("템플릿 변경…");
                var dialog = Assert.IsType<TemplateWindow>(manager.Templates);
                dialog.Width = 400;
                dialog.Height = 440;
                HeadlessUi.Pump(Task.Delay(80));
                Assert.Empty(dialog.GetVisualDescendants().OfType<TextBox>());
                Assert.Single(dialog.GetVisualDescendants().OfType<TextBlock>(), l => l.Text == "이 작품에 적용 중");
                Assert.DoesNotContain(dialog.GetVisualDescendants().OfType<Button>(), b => b.Content as string == "이 템플릿으로 만들기");
                Assert.DoesNotContain(dialog.GetVisualDescendants().OfType<Button>(), b => b.Content is "견본 플레이");
                ClickTemplate(dialog, "현재 작품에 이 버전 적용");
                Assert.True(TemplateButton(dialog, "목록으로").IsFocused);
                EscapeTemplate(dialog);
                Assert.Equal(pin, session.SelectedPlayer(project).Binding);
                ClickTemplate(dialog, "현재 작품에 이 버전 적용");
                ClickTemplate(dialog, "버전 변경 확인");
                var updated = pin with { Fingerprint = next.Fingerprint, Version = next.Manifest.Version };
                project = session.Project()!.Project!;
                Assert.DoesNotContain(dialog.GetVisualDescendants().OfType<Button>(), b => b.Content is "폴더로 복구");
                Assert.Equal(updated, session.SelectedPlayer(project).Binding);
                Assert.DoesNotContain(dialog.GetVisualDescendants().OfType<Button>(), b => b.Content is "설치 제거");
                Assert.Equal(3, session.TemplateList().Count);
                ClickTemplate(dialog, "닫기");
                Assert.Contains("Classic 1.1.0", manager.ProjectDetails.Lines);
                manager.ProjectsHead.Click("새 프로젝트");
                Assert.Equal(Screen.Projects, manager.Screen);
                var form = Assert.IsType<TemplateWindow>(manager.Templates);
                var template = ProjectPicker(form);
                var versions = ProjectPicker(form, "ProjectVersion");
                Assert.Equal(2, template.ItemCount);
                Assert.Equal("Classic", template.SelectedItem);
                Assert.Equal("1.1.0", versions.SelectedItem);
                versions.SelectedIndex = 1;
                Assert.Equal("1.0.0", versions.SelectedItem);
                template.SelectedIndex = 1;
                Assert.Equal("Cycle", template.SelectedItem);
                Assert.Equal(0, versions.SelectedIndex);
                EscapeTemplate(form);
                Assert.Equal(updated, session.SelectedPlayer(project).Binding);
                manager.Nav.Click("템플릿");
                Assert.Equal(2, manager.TemplateRows.Count);
                manager.TemplateRows[0].Open();
                Assert.Equal("1.1.0", manager.TemplateHead.VersionPicker!.SelectedItem);
                manager.TemplateHead.VersionPicker.SelectedIndex = 1;
                Assert.Equal("1.0.0", manager.TemplateHead.VersionPicker!.SelectedItem);
                manager.TemplateHead.Click("이 템플릿으로 만들기…");
                Assert.Equal("1.0.0", ProjectPicker(manager.Templates!, "ProjectVersion").SelectedItem);
                EscapeTemplate(manager.Templates!);
                Assert.Equal(updated, session.SelectedPlayer(project).Binding);
                manager.TemplateHead.Click("견본 실행");
                for (int i = 0; i < 100 && session.TemplateSampleStatus() == null; i++) HeadlessUi.Pump(Task.Delay(25));
                Assert.Contains("studioHome", Assert.Single(bench.Starter.Arguments));
                Assert.NotEqual(project.Folder, bench.Starter.Arguments[0][1]);
                Assert.Equal(project.Folder, session.Project()!.Project!.Folder);
                Assert.Equal(updated, session.SelectedPlayer(project).Binding);
                Assert.Equal("견본 실행 요청 중", session.TemplateSampleStatus());
                Assert.Equal(GameState.Closed, session.InspectGame(project.Folder));
                bench.Starter.ExitsAtOnce = true;
                Assert.Null(session.TemplateSampleStatus());
                manager.TemplateHead.Click("이 템플릿으로 만들기…");
                var played = Assert.IsType<TemplateWindow>(manager.Templates);
                Assert.Equal("1.0.0", ProjectPicker(played, "ProjectVersion").SelectedItem);
                Assert.True(TemplateButton(played, "견본으로 시작") is RadioButton { IsChecked: true });
                ProjectPicker(played, "ProjectVersion").SelectedIndex = 0;
                Assert.True(TemplateButton(played, "시작 자료로 시작") is RadioButton { IsChecked: true });
                EscapeTemplate(played);
                manager.Nav.Click("프로젝트");
                Assert.Contains("Classic 1.1.0", manager.ProjectDetails.Lines);
                Assert.Equal(next.Fingerprint, session.SelectedPlayer(session.Project()!.Project!).Package!.Fingerprint);
            }
            finally { bench.Starter.ExitsAtOnce = true; manager.Templates?.Close(); manager.Close(); }
        });
    }
}
