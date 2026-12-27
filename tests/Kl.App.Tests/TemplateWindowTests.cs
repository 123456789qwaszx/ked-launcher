using Avalonia;
using Avalonia.Automation;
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
    public void TemplatesFromConfigurationImportAndOpenAnIndependentCopy(string game, bool narrow)
    {
        using Bench bench = new();
        using TempFolder temp = new();
        string path = TemplateFixture.Package(temp, game);
        // 두 자료의 원본이 같아도 어느 쪽을 복사했는지 구별한다.
        const string script = "game/script/index.json";
        var starter = Path.Combine(path, "Starter", script);
        File.AppendAllText(starter, "\n");
        var manifest = Path.Combine(path, "ked-template.json");
        var json = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllBytes(manifest))!;
        json["files"]!.AsArray().Single(f => (string?)f!["path"] == "Starter/" + script)!["sha256"] =
            Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(starter)));
        File.WriteAllText(manifest, json.ToJsonString());
        var session = new LauncherSession(bench.Paths, new ToolsFile("owner", [Fake.Tool]),
            new FolderReleaseSource(bench.Source), bench.Starter, new(0, 8, 2));
        HeadlessUi.Run(() =>
        {
            var manager = new MainWindow(session,null,false);
            manager.Show();
            try
            {


                manager.Nav.Click("템플릿");
                manager.ManageTemplates(install: true);
                var import = Assert.IsType<TemplateWindow>(manager.Templates);
                HeadlessUi.Pump(import.Import(path));
                Assert.Empty(bench.Starter.Started);
                Assert.Null(session.Project());
                Dispatcher.UIThread.RunJobs();
                Assert.Null(manager.Templates);
                Assert.Contains("추가됨", manager.TemplateHead.Lines);
                RenderShots.Save(manager, "detail-" + game);
                manager.TemplateHead.Click("이 템플릿으로 만들기…");
                var dialog = CreationPage(manager);
                dialog.Width = narrow ? 820 : 1280;
                Dispatcher.UIThread.RunJobs();
                Dispatcher.UIThread.RunJobs();
                string title = narrow ? "오늘의 선택" : "여름의 끝";
                var fields = dialog.GetVisualDescendants().OfType<TextBox>();
                var name = fields.Single(b => b.Name == "WorkName");
                Assert.True(name.IsFocused);
                name.Text = title;
                string parent = Directory.CreateDirectory(Path.Combine(bench.Work, "내 작품 모음")).FullName;
                fields.Single(b => b.Name == "ParentFolder").Text = parent;
                Assert.Equal(parent, fields.Single(b => b.Name == "ParentFolder").Text);
                HeadlessUi.Pump(Task.Delay(80));
                RenderShots.Save(dialog, narrow ? "templates-narrow" : "templates");
                ClickTemplate(dialog, "프로젝트 만들기");
                for (int i = 0; i < 100 && manager.Screen == Screen.NewProject; i++) HeadlessUi.Pump(Task.Delay(30));
                Assert.Null(manager.Templates);
                Assert.Equal(title, session.Project()!.Project!.Name);
                Assert.Equal(Path.Combine(parent, title), session.Project()!.Project!.Folder);
                Assert.Equal(File.ReadAllText(starter), File.ReadAllText(Path.Combine(parent, title, script)));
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
                var form = CreationPage(w);
                var fields = form.GetVisualDescendants().OfType<TextBox>();
                var name = fields.Single(t => t.Name == "WorkName");
                fields.Single(t => t.Name == "ParentFolder").Text = bench.Work;
                var button = TemplateButton(form, "프로젝트 만들기");
                Assert.True(button.IsDefault);
                name.Text = "기존";
                string original = Path.Combine(Directory.CreateDirectory(Path.Combine(bench.Work, name.Text)).FullName, "keep");
                File.WriteAllText(original, "원본");
                ClickTemplate(form, "프로젝트 만들기");
                for (int i = 0; i < 100 && !button.IsEnabled; i++) HeadlessUi.Pump(Task.Delay(30));
                Assert.Equal(Screen.NewProject, w.Screen);
                Assert.Equal("원본", File.ReadAllText(original));
                Assert.Empty(session.RecentProjects);
                Assert.Contains(form.GetVisualDescendants().OfType<TextBlock>(), t => t.Text?.Contains("만들 수 없습니다") == true);
                name.Text = "여름 방송";
                HeadlessUi.Pump(Task.Delay(100));
                RenderShots.Save(form, "r05-create");
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.False(button.IsEnabled);
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                for (int i = 0; i < 120 && w.Screen == Screen.NewProject; i++) HeadlessUi.Pump(Task.Delay(30));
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
                var blocked = CreationPage(w);
                var inputs = blocked.GetVisualDescendants().OfType<TextBox>();
                inputs.Single(t => t.Name == "WorkName").Text = "다른 작품";
                inputs.Single(t => t.Name == "ParentFolder").Text = bench.Work;
                ClickTemplate(blocked, "프로젝트 만들기");
                Assert.Equal(Screen.NewProject, w.Screen);
                Assert.False(Directory.Exists(Path.Combine(bench.Work, "다른 작품")));
                Assert.Equal(current, session.WorkspaceFolder);
                Assert.Equal(current, Assert.Single(session.RecentProjects));
                EscapeTemplate(blocked);
                session.DetachWorkspace();
            }
            finally { w.Templates?.Close(); w.Close(); }
        });
    }

    private static MainWindow CreationPage(MainWindow window)
    {
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(Screen.NewProject, window.Screen);
        Assert.Null(window.Templates);
        Assert.Empty(window.OwnedWindows);
        Assert.Empty(window.GetVisualDescendants().OfType<RadioButton>());
        Assert.DoesNotContain(window.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "시작 방식");
        Assert.DoesNotContain(window.GetVisualDescendants().OfType<Button>(), b => b.Content is "만들기만" or "만들고 열기");
        Assert.Same(TemplateButton(window, "프로젝트 만들기"),
            Assert.Single(window.GetVisualDescendants().OfType<Button>(), b => b.IsDefault));
        return window;
    }

    private static ComboBox ProjectVersion(Window window) =>
        window.GetVisualDescendants().OfType<ComboBox>().Single(b => b.Name == "ProjectVersion");

    private static IEnumerable<Button> TemplateCards(Window window) =>
        window.GetVisualDescendants().OfType<Button>().Where(b => b.Name == "TemplateCard");

    private static string? SelectedCard(Window window) =>
        AutomationProperties.GetName(TemplateCards(window).Single(b => AutomationProperties.GetItemStatus(b) == "선택됨"));

    private static void SelectCard(Window window, string name)
    {
        var card = TemplateCards(window).Single(b => AutomationProperties.GetName(b) == name);
        card.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(name, SelectedCard(window));
    }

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
    public void CreationDetailsAreCollapsedAndIndependentOfSelectionAndForm()
    {
        using Bench bench = new();
        using TempFolder temp = new();
        var session = bench.Open(new(0, 9, 1));
        BundleClassic(bench, temp);
        HeadlessUi.Run(() =>
        {
            var w = new MainWindow(session, null, false);
            w.Show();
            try
            {
                w.ProjectsHead.Click("새 프로젝트");
                CreationPage(w);
                IEnumerable<Button> Buttons() => w.GetVisualDescendants().OfType<Button>();
                Button Named(string name) => Buttons().Single(b => AutomationProperties.GetName(b) == name);
                void Click(Button button)
                {
                    button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Dispatcher.UIThread.RunJobs();
                }
                void CheckCollapsed()
                {
                    Assert.Equal(2, Buttons().Count(b => b.Name == "TemplateDetails" &&
                        AutomationProperties.GetName(b)?.EndsWith("펼치기") == true));
                    Assert.Empty(w.GetVisualDescendants().OfType<Image>());
                }
                CheckCollapsed();
                Assert.Equal("Classic", SelectedCard(w));
                var name = w.GetVisualDescendants().OfType<TextBox>().Single(b => b.Name == "WorkName");
                var parent = w.GetVisualDescendants().OfType<TextBox>().Single(b => b.Name == "ParentFolder");
                var submit = TemplateButton(w, "프로젝트 만들기");
                Assert.StartsWith("새 프로젝트 ", name.Text);
                HeadlessUi.Pump(Task.Delay(80));
                RenderShots.Save(w, "creation-collapsed");
                double Y(Control control) => control.TranslatePoint(default, w)!.Value.Y;
                double top = Y(submit);
                Assert.InRange(top - Y(parent) - parent.Bounds.Height, 0, 85);
                Click(Named("Cycle 상세 설명 펼치기"));
                Assert.Equal("Classic", SelectedCard(w));
                Assert.True(submit.IsEffectivelyEnabled);
                Click(Named("Classic 상세 설명 펼치기"));
                Assert.Equal(2, Buttons().Count(b => b.Name == "TemplateDetails" &&
                    AutomationProperties.GetName(b)?.EndsWith("접기") == true));
                Click(Named("Cycle 상세 설명 접기"));
                HeadlessUi.Pump(Task.Delay(80));
                Assert.Equal(top, Y(submit));
                RenderShots.Save(w, "creation-expanded");
                name.Text = "밤의 방송실";
                parent.Text = bench.Work;
                SelectCard(w, "Cycle");
                Assert.False(submit.IsEffectivelyEnabled);
                if (RenderShots.Enabled)
                {
                    Assert.Equal(8, w.GetVisualDescendants().OfType<Image>().Count());
                    Click(Named("선택지 확대"));
                    var viewer = Assert.Single(w.OwnedWindows);
                    Assert.Equal("선택지", viewer.Title);
                    EscapeTemplate(viewer);
                    Assert.Empty(w.OwnedWindows);
                }
                Assert.Equal("Cycle", SelectedCard(w));
                Click(TemplateButton(w, "이름 ↑"));
                Assert.Equal("Cycle", AutomationProperties.GetName(TemplateCards(w).First()));
                Click(TemplateButton(w, "이름 ↓"));
                w.Width = 820;
                w.Height = 520;
                SelectCard(w, "Classic");
                HeadlessUi.Pump(Task.Delay(100));
                RenderShots.Save(w, "creation-expanded-small");
                Assert.Equal("밤의 방송실", name.Text);
                Assert.Equal(bench.Work, parent.Text);
                Assert.InRange(Y(submit) - Y(parent) - parent.Bounds.Height, 0, 85);
                Click(Named("Classic 상세 설명 접기"));
                CheckCollapsed();
                Click(Named("Classic 상세 설명 펼치기"));
                EscapeTemplate(w);
                w.ProjectsHead.Click("새 프로젝트");
                CreationPage(w);
                CheckCollapsed();
                Assert.Empty(session.RecentProjects);
                Assert.Empty(session.TemplateList());
            }
            finally { w.Close(); }
        });
    }

    [Fact]
    public void NewProjectUsesChosenReleaseAndKeepsSelectionIfWorkspaceIsMissing()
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
                var form = CreationPage(w);
                Assert.Equal(3, TemplateCards(form).Count());
                SelectCard(form, "푸른 여름");
                var version = ProjectVersion(form);
                Assert.Equal("v2", version.SelectedItem);
                version.SelectedIndex = 1;
                Assert.Equal("v1", version.SelectedItem);
                var fields = form.GetVisualDescendants().OfType<TextBox>();
                fields.Single(t => t.Name == "WorkName").Text = "여름의 끝";
                fields.Single(t => t.Name == "ParentFolder").Text = bench.Work;
                RenderShots.Save(form, "l04-release");
                ClickTemplate(form, "프로젝트 만들기");
                for (int i = 0; i < 100 && w.Screen == Screen.NewProject; i++) HeadlessUi.Pump(Task.Delay(30));
                Assert.Null(w.Templates);
                var folder = Path.Combine(bench.Work, "여름의 끝");
                Assert.Equal(first, LauncherSession.SelectedLayout(folder));
                Assert.Equal(Screen.Projects, w.Screen);
                Assert.Equal(folder, w.ProjectDetails.Tool);
                Assert.Equal(folder, Assert.Single(w.ProjectRows).Tool);
                Assert.Contains("작업 공간을 열지 못했습니다", w.StatusText);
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
                var dialog = CreationPage(manager);
                Assert.Equal("Cycle", SelectedCard(dialog));
                Assert.Empty(bench.Starter.Started);
                dialog.GetVisualDescendants().OfType<TextBox>().Single(b => b.Name == "WorkName").Text = "";
                ClickTemplate(dialog, "프로젝트 만들기");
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
                var form = CreationPage(manager);
                var versions = ProjectVersion(form);
                Assert.Equal(2, TemplateCards(form).Count());
                Assert.Equal("Classic", SelectedCard(form));
                Assert.Equal("1.1.0", versions.SelectedItem);
                versions.SelectedIndex = 1;
                Assert.Equal("1.0.0", versions.SelectedItem);
                SelectCard(form, "Cycle");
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
                Assert.Equal("1.0.0", ProjectVersion(CreationPage(manager)).SelectedItem);
                EscapeTemplate(manager);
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
                var played = CreationPage(manager);
                Assert.Equal("1.0.0", ProjectVersion(played).SelectedItem);
                Assert.Empty(played.GetVisualDescendants().OfType<RadioButton>());
                ProjectVersion(played).SelectedIndex = 0;
                Assert.Equal("1.1.0", ProjectVersion(played).SelectedItem);
                EscapeTemplate(played);
                manager.Nav.Click("프로젝트");
                Assert.Contains("Classic 1.1.0", manager.ProjectDetails.Lines);
                Assert.Equal(next.Fingerprint, session.SelectedPlayer(session.Project()!.Project!).Package!.Fingerprint);
            }
            finally { bench.Starter.ExitsAtOnce = true; manager.Templates?.Close(); manager.Close(); }
        });
    }
}
