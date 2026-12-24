using Avalonia.Headless;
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
    public void BundledTemplateCanBeRemovedAndAddedAgainWithoutLosingTheProject()
    {
        using Bench bench = new();
        using TempFolder temp = new();
        var session = bench.Open(new(0, 9, 1));
        var folder = TemplateFixture.Package(temp, "classic");
        var id = CatalogTemplate.Classic;
        var feed = Directory.CreateDirectory(Path.Combine(bench.Paths.Root, "template-feed", id, "v1.0.0")).FullName;
        var zip = Path.Combine(feed, id + "-v1.0.0.zip");
        System.IO.Compression.ZipFile.CreateFromDirectory(folder, zip);
        static string Hash(string file) => Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(file)));
        File.WriteAllText(Path.Combine(feed, "release.json"), Fake.Manifest(id, "1.0.0", sha256: Hash(zip)));
        File.WriteAllText(Path.Combine(feed, "ked-template.sha256"), Hash(Path.Combine(folder, "ked-template.json")));
        HeadlessUi.Run(() =>
        {
            var w = new MainWindow(session, null, false);
            w.Show();
            try
            {
                w.OnKey(Key.N, KeyModifiers.Control);
                w.Nav.Click("템플릿");
                Assert.DoesNotContain("다운로드", w.TemplateHead.Buttons);
                w.TemplateRows[1].Open();
                Assert.Contains("준비 중", w.TemplateHead.Lines);
                Assert.DoesNotContain("추가", w.TemplateHead.Buttons);
                void Add()
                {
                    w.TemplateHead.Click("추가");
                    for (int i = 0; i < 150 && w.TemplateHead.Buttons.Contains("추가 취소"); i++)
                        HeadlessUi.Pump(Task.Delay(20));
                    Assert.Contains("추가됨", w.TemplateHead.Lines);
                }
                Assert.Empty(session.TemplateList());
                w.TemplateRows[0].Open();
                if (RenderShots.Enabled)
                {
                    HeadlessUi.Pump(Task.Delay(100));
                    RenderShots.Save(w, "catalog-bundled");
                }
                Add();
                var package = Assert.Single(session.TemplateList()).Package!;
                var project = session.CreateTemplateProject(package, bench.Work, "원본 유지").Project!;
                w.TemplateHead.Click("제거");
                w.TemplateHead.Click("취소");
                Assert.Single(session.TemplateList());
                w.TemplateHead.Click("제거");
                w.TemplateHead.Click("제거 확인");
                Assert.Empty(session.TemplateList());
                Assert.True(File.Exists(zip));
                Assert.True(File.Exists(Path.Combine(project.Folder, "ked-project.json")));
                Add();
                Assert.Equal(package.Fingerprint, Assert.Single(session.TemplateList()).Package!.Fingerprint);
                Assert.Null(session.SelectedPlayer(project).Problem);
                Assert.DoesNotContain("다운로드", w.TemplateHead.Buttons);
                Assert.Empty(w.OwnedWindows);
                Assert.Empty(bench.Starter.Started);
                w.Nav.Click("프로젝트");
                Assert.Contains(id, w.DownloadedTemplates!.Buttons);
            }
            finally { w.Close(); }
        });
    }

    [Fact]
    public void CatalogScreenshotsOpenWithoutPlayerOrProjectAndReturnToSelection()
    {
        using Bench bench = new();
        var session = bench.Open();
        HeadlessUi.Run(() =>
        {
            var bar = new CompanionWindow(session);
            bar.Show();
            try
            {
                ClickBar(bar, "새 프로젝트");
                var w = Assert.IsType<MainWindow>(bar.Manager);
                void Capture(string name)
                {
                    if (!RenderShots.Enabled) return;
                    HeadlessUi.Pump(Task.Delay(130));
                    RenderShots.Save(w, name);
                }
                Assert.Equal(Screen.Projects, w.Screen);
                w.DownloadedTemplates!.Click("템플릿 둘러보기");
                Assert.Equal(Screen.Templates, w.Screen);
                Assert.Empty(w.OwnedWindows);
                var row = w.TemplateRows.Single(t => t.Tool == CatalogTemplate.Classic);
                Assert.Contains("선택지", row.Lines);
                Assert.Single(row.Buttons);
                Assert.Empty(row.Root.GetVisualDescendants().OfType<Image>());
                Capture("catalog");
                row.Open();
                Assert.Equal(2, w.TemplateRows.Count);
                Assert.Contains("준비 중", w.TemplateHead.Lines);
                w.TemplateRows[0].Open();
                Assert.DoesNotContain("다운로드", w.TemplateHead.Buttons);
                w.TemplateRows[0].Open();
                Assert.DoesNotContain("이 템플릿으로 만들기…", w.TemplateHead.Buttons);
                Assert.DoesNotContain("체험하기", w.TemplateHead.Buttons);
                Assert.DoesNotContain("템플릿 가져오기…", w.TemplateHead.Buttons);
                Capture("catalog-detail");
                if (RenderShots.Enabled)
                {
                    Assert.Equal(8, w.TemplateHead.Buttons.Count(b => b.EndsWith(" 확대")));
                    var tile = w.GetVisualDescendants().OfType<Button>()
                        .Single(b => Avalonia.Automation.AutomationProperties.GetName(b) == "타이틀 확대");
                    void Click(Button button) => button.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                    Click(tile);
                    var viewer = w.OwnedWindows.Single();
                    Assert.Equal("타이틀", viewer.Title);
                    RenderShots.Save(viewer, "catalog-preview");
                    Assert.True(viewer.Width <= w.Bounds.Width * .8);
                    Assert.True(viewer.Height <= w.Bounds.Height * .8);
                    Button Arrow(string label) => viewer.GetVisualDescendants().OfType<Button>()
                        .Single(b => Avalonia.Automation.AutomationProperties.GetName(b) == label);
                    Click(Arrow("다음 스크린샷"));
                    Assert.Equal("대화창", viewer.Title);
                    Click(Arrow("이전 스크린샷"));
                    Assert.Equal("타이틀", viewer.Title);
                    viewer.KeyPress(Key.Right, RawInputModifiers.None, PhysicalKey.ArrowRight, null);
                    Assert.Equal("대화창", viewer.Title);
                    viewer.KeyPress(Key.Left, RawInputModifiers.None, PhysicalKey.ArrowLeft, null);
                    Assert.Equal("타이틀", viewer.Title);
                    viewer.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
                    Assert.Empty(w.OwnedWindows);
                }
                w.Width = 820;
                w.Height = 520;
                Capture("catalog-narrow");
                Assert.True(w.OnKey(Key.Escape, KeyModifiers.None));
                w.TemplateRows[1].Open();
                Assert.Contains(w.TemplateHead.Lines, line => line.Contains("일정"));
                Assert.DoesNotContain("타이틀 확대", w.TemplateHead.Buttons);
                Assert.True(w.OnKey(Key.Left, KeyModifiers.Alt));
                Assert.Equal(2, w.TemplateRows.Count);
                Assert.Empty(session.TemplateList());
                Assert.Empty(session.RecentProjects);
                Assert.Empty(bench.Starter.Started);
                Assert.Null(w.Editor);
            }
            finally { bar.Manager?.Close(); bar.Close(); }
        });
    }

    [Fact]
    public void TemplateCopyIsOnlySelectableAfterConfirmation()
    {
        using Bench bench = new();
        using TempFolder temp = new();
        var session = bench.Open(new(0, 9, 1));
        var path = TemplateFixture.Package(temp, "classic");
        TemplateFixture.EnableEditor(path);
        var game = session.InstallTemplate(path).Package!;
        var project = session.CreateTemplateProject(game, bench.Work, "작품").Project!;
        session.OpenProject(project.Folder);
        HeadlessUi.Run(() =>
        {
            var w = new MainWindow(session, null, false);
            w.Show();
            try
            {
                w.Nav.Click("템플릿");
                w.TemplateRows[0].Open();
                w.TemplateHead.Click("복사본 만들기…");
                Dispatcher.UIThread.RunJobs();
                var form = w.OwnedWindows.Single();
                form.GetVisualDescendants().OfType<TextBox>().Single(t => t.Name == "TemplateCopyName").Text = "여름";
                ClickTemplate(form, "복사본 만들기");
                var item = Assert.Single(session.UserTemplates());
                Assert.Empty(session.Releases(item));
                ClickTemplate(w, "편집본 열기");
                var edit = w.OwnedWindows.Single();
                Assert.IsType<GameEditorPage>(edit.Content);
                edit.Close();
                Dispatcher.UIThread.RunJobs();
                ClickTemplate(w, "새 버전 확정…");
                ClickTemplate(w.OwnedWindows.Single(), "확정");
                var version = Assert.Single(session.Releases(item));
                Assert.Null(LauncherSession.SelectedLayout(project.Folder));
                w.Nav.Click("프로젝트");
                w.ProjectDetails.Click("템플릿 변경…");
                Dispatcher.UIThread.RunJobs();
                ClickTemplate(w.Templates!, "여름 · v1 적용…");
                ClickTemplate(w.Templates!, "적용 확인");
                Assert.Equal(version, LauncherSession.SelectedLayout(project.Folder));
                ClickTemplate(w.Templates!, "닫기");
                Assert.Contains(version.Label, w.ProjectDetails.Lines);
            }
            finally { w.Templates?.Close(); w.Close(); }
        });
    }

    [Fact]
    public void CatalogCreatesIndependentProjectWithoutOpeningEditor()
    {
        using Bench bench = new();
        using TempFolder temp = new();
        var session = bench.Open(new(0, 9, 1));
        var path = TemplateFixture.Package(temp, "classic");
        TemplateFixture.EnableEditor(path);
        Assert.Null(session.InstallTemplate(path).Problem);
        HeadlessUi.Run(() =>
        {
            var w = new MainWindow(session, null, false);
            w.Show();
            try
            {
                Assert.True(w.OnKey(Key.N, KeyModifiers.Control));
                Assert.Equal(Screen.Projects, w.Screen);
                Assert.Contains(CatalogTemplate.Classic, w.DownloadedTemplates!.Buttons);
                Assert.DoesNotContain(CatalogTemplate.Cycle, w.DownloadedTemplates.Buttons);
                Assert.Null(session.Project());
                Assert.Null(w.Editor);
                w.DownloadedTemplates.Click(CatalogTemplate.Classic);
                var form = Assert.IsType<TemplateWindow>(w.Templates);
                Dispatcher.UIThread.RunJobs();
                var fields = form.GetVisualDescendants().OfType<TextBox>();
                fields.Single(t => t.Name == "WorkName").Text = "새 방송";
                fields.Single(t => t.Name == "ParentFolder").Text = bench.Work;
                ClickTemplate(form, "새 프로젝트 만들기");
                for (int i = 0; i < 100 && w.Templates != null; i++) HeadlessUi.Pump(Task.Delay(30));
                Assert.Null(w.Editor);
                Assert.Equal(Path.Combine(bench.Work, "새 방송"), session.Project()!.Project!.Folder);
                Assert.Equal("classic", session.Workbench()!.Current!.Name);
                Assert.Empty(bench.Starter.Started);
                Assert.Equal(Screen.Workbench, w.Screen);
            }
            finally { w.Templates?.Close(); w.Close(); }
        });
    }
}
