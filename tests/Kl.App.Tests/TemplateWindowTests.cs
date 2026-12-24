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
            var bar = new CompanionWindow(session);
            bar.Show();
            try
            {
                ClickBar(bar, "게임 구성");
                var manager = Assert.IsType<MainWindow>(bar.Manager);
                manager.ProjectsEmpty!.Click("새 프로젝트");
                manager.DownloadedTemplates!.Click("템플릿 둘러보기");
                manager.TemplateHead.Click("템플릿 가져오기…");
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
                ClickTemplate(dialog, sample ? "견본 사본 만들기" : "새 프로젝트 만들기");
                for (int i = 0; i < 100 && manager.Templates != null; i++) HeadlessUi.Pump(Task.Delay(30));
                Assert.Null(manager.Templates);
                Assert.Equal(title, session.Project()!.Project!.Name);
                Assert.Equal(Path.Combine(parent, title), session.Project()!.Project!.Folder);
                Assert.Equal(game, session.Workbench()!.Current!.Name);
                Assert.Contains("버전 관리", manager.WorkbenchHead.Buttons);
                Assert.DoesNotContain("Player 템플릿", manager.WorkbenchHead.Buttons);
                Assert.True(manager.WorkbenchHead.IsEnabled("게임 열기"));
                Assert.Empty(bench.Starter.Arguments);
                manager.WorkbenchHead.Click("게임 열기");
                Assert.Contains("studioHome", Assert.Single(bench.Starter.Arguments));
                Assert.Equal(!sample, manager.ToolRow.IsEnabled("미리보기"));
                HeadlessUi.Pump(Task.Delay(350));
                RenderShots.Save(manager, "work-" + game);
                manager.Close();
                HeadlessUi.Pump(Task.Delay(60));
                CheckTemplate(bar, title + (sample ? " · Cycle" : " · Classic"), Look.Ok);
                RenderShots.Save(bar, "toolbar-" + game);
                // 새로고침 사이 Player가 종료되면 ‘게임으로’에서 다시 켜지 않는다.
                bench.Starter.ExitsAtOnce = true;
                ClickBar(bar, "게임으로");
                Assert.Single(bench.Starter.Arguments);
                Assert.True(TemplateButton(bar, "게임 열기").IsEnabled);
                Assert.False(File.Exists(Path.Combine(parent, title, "player-request.json")));
            }
            finally { bar.Manager?.Templates?.Close(); bar.Close(); }
        });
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
    public void TemplateSampleEntryNeedsNoLegacyPlayerAndNeverAutostarts()
    {
        using Bench bench = new();
        using TempFolder temp = new();
        var session = new LauncherSession(bench.Paths, new ToolsFile("owner", [Fake.Tool]),
            new FolderReleaseSource(bench.Source), bench.Starter, new(0, 8, 2));
        Assert.Null(session.InstallTemplate(TemplateFixture.Package(temp, "cycle")).Problem);
        HeadlessUi.Run(() =>
        {
            var bar = new CompanionWindow(session, manage: true);
            bar.Show();
            try
            {
                var manager = bar.Manager!;
                Assert.DoesNotContain("견본 열기", manager.ProjectsEmpty!.Buttons);
                manager.ProjectsEmpty.Click("새 프로젝트");
                manager.DownloadedTemplates!.Click(CatalogTemplate.Cycle);
                Dispatcher.UIThread.RunJobs();
                var dialog = Assert.IsType<TemplateWindow>(manager.Templates);
                Assert.Empty(bench.Starter.Started);
                ClickTemplate(dialog, "새 프로젝트 만들기");
                Assert.True(dialog.GetVisualDescendants().OfType<TextBox>().Single(b => b.Name == "WorkName").IsFocused);
                EscapeTemplate(dialog);
                Assert.Equal(Screen.Projects, manager.Screen);
                Assert.NotNull(manager.DownloadedTemplates);
                Assert.Null(manager.Templates);
                Assert.Null(session.Project());
                Assert.Empty(bench.Starter.Started);
            }
            finally { bar.Manager?.Templates?.Close(); bar.Close(); }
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
        FakeProject.AddStory(project.Folder, "extra", game: true);
        session.OpenProject(project.Folder);
        session.SelectStory(project.Folder, "cycle");
        var pin = session.SelectedPlayer(project).Binding!;
        Assert.Null(session.RemoveTemplate(pin.TemplateId, pin.Version));
        HeadlessUi.Run(() =>
        {
            var bar = new CompanionWindow(session, manage: true);
            bar.Show();
            try
            {
                var manager = bar.Manager!;
                CheckTemplate(bar, project.Name + " · 설치 복구 필요", Look.Blocked, "설치 복구");
                Assert.DoesNotContain("게임 열기", manager.WorkbenchHead.Buttons);
                ClickBar(bar, "설치 복구");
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
                manager.ProjectDetails.Click("프로젝트 편집");
                Assert.True(manager.WorkbenchHead.IsEnabled("게임 열기"));
                Assert.False(manager.ToolRow.IsEnabled("미리보기"));
                Assert.False(Assert.Single(manager.StoryViews).IsEnabled("비교 재생"));
                File.Delete(Path.Combine(project.Folder, "ked-player.json"));
                manager.Close();
                ClickBar(bar, "게임 구성");
                manager = bar.Manager!;
                Assert.DoesNotContain("Player 템플릿", manager.WorkbenchHead.Buttons);
                manager.ProjectDetails.Click("설치 복구…");
                dialog = Assert.IsType<TemplateWindow>(manager.Templates);
                Assert.Contains(dialog.GetVisualDescendants().OfType<TextBlock>(), b => b.Text?.Contains("ked-player.json") == true);
                Assert.DoesNotContain(dialog.GetVisualDescendants().OfType<Button>(), b => b.Content is "기존 Player로 만들기" or "견본 플레이");
                Assert.Empty(bench.Starter.Started);
            }
            finally { bar.Manager?.Templates?.Close(); bar.Close(); }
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
        session.SelectStory(project.Folder, "classic");
        var pin = session.SelectedPlayer(project).Binding!;
        string manifest = Path.Combine(path, "ked-template.json");
        File.WriteAllText(manifest, File.ReadAllText(manifest).Replace("1.0.0", "1.1.0"));
        var next = session.InstallTemplate(path).Package!;
        Assert.Null(session.InstallTemplate(TemplateFixture.Package(temp, "cycle")).Problem);
        HeadlessUi.Run(() =>
        {
            var bar = new CompanionWindow(session, manage: true);
            bar.Show();
            try
            {
                var manager = bar.Manager!;
                manager.ProjectDetails.Click("버전 관리…");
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
                Assert.Equal(updated, session.SelectedPlayer(project).Binding);
                var remove = dialog.GetVisualDescendants().OfType<Button>().First(b => b.Content as string == "설치 제거");
                remove.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                EscapeTemplate(dialog);
                Assert.Equal(3, session.TemplateList().Count);
                ClickTemplate(dialog, "닫기");
                Assert.Contains("Classic 1.1.0", manager.ProjectDetails.Lines);
                manager.ProjectsHead.Click("새 프로젝트");
                Assert.Equal(Screen.Projects, manager.Screen);
                Assert.Single(manager.DownloadedTemplates!.Buttons, b => b == CatalogTemplate.Classic);
                Assert.Contains(CatalogTemplate.Cycle, manager.DownloadedTemplates.Buttons);
                HeadlessUi.Pump(Task.Delay(80));
                RenderShots.Save(manager, "downloaded-recent");
                Assert.True(manager.OnKey(Key.Down, KeyModifiers.None));
                var selected = Assert.IsType<Button>(manager.FocusManager!.GetFocusedElement());
                Assert.StartsWith("Cycle", Avalonia.Automation.AutomationProperties.GetName(selected));
                Assert.Equal(updated, session.SelectedPlayer(project).Binding);
                manager.Nav.Click("템플릿");
                Assert.Equal(2, manager.TemplateRows.Count);
                manager.TemplateRows[0].Open();
                Assert.Equal("1.1.0", manager.TemplateHead.VersionPicker!.SelectedItem);
                manager.TemplateHead.VersionPicker.SelectedIndex = 1;
                Assert.Equal("1.0.0", manager.TemplateHead.VersionPicker!.SelectedItem);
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
                manager.Nav.Click("프로젝트");
                Assert.Contains("Classic 1.1.0", manager.ProjectDetails.Lines);
                manager.ProjectDetails.Click("프로젝트 편집");
                Assert.Contains(next.Label, manager.WorkbenchHead.Lines);
            }
            finally { bench.Starter.ExitsAtOnce = true; bar.Manager?.Templates?.Close(); bar.Close(); }
        });
    }
}
