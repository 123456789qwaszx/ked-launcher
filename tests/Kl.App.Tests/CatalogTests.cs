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
    private static string BundleClassic(Bench bench, TempFolder temp)
    {
        var folder = TemplateFixture.Package(temp, "classic");
        var id = CatalogTemplate.Classic;
        var feed = Directory.CreateDirectory(Path.Combine(bench.Paths.Root, "template-feed", id, "v1.0.0")).FullName;
        var zip = Path.Combine(feed, id + "-v1.0.0.zip");
        System.IO.Compression.ZipFile.CreateFromDirectory(folder, zip);
        static string Hash(string file) => Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(file)));
        File.WriteAllText(Path.Combine(feed, "release.json"), Fake.Manifest(id, "1.0.0", sha256: Hash(zip)));
        File.WriteAllText(Path.Combine(feed, "ked-template.sha256"), Hash(Path.Combine(folder, "ked-template.json")));
        return zip;
    }

    private sealed class TemplateBundleAttribute : TheoryAttribute
    {
        public TemplateBundleAttribute()
        {
            if (Environment.GetEnvironmentVariable("KL_TEST_TEMPLATE_FEED") == null)
                Skip = "Classic과 Cycle이 들어 있는 KL_TEST_TEMPLATE_FEED 폴더가 필요합니다.";
        }
    }

    [TemplateBundle]
    [InlineData(CatalogTemplate.Classic, false)]
    [InlineData(CatalogTemplate.Classic, true)]
    [InlineData(CatalogTemplate.Cycle, false)]
    [InlineData(CatalogTemplate.Cycle, true)]
    public async Task BundledProjectOnFirstUse(string id, bool installed)
    {
        using Bench bench = new();
        string feed = Environment.GetEnvironmentVariable("KL_TEST_TEMPLATE_FEED")!;
        foreach (var file in Directory.EnumerateFiles(feed, "*", SearchOption.AllDirectories))
        {
            var path = Path.Combine(bench.Paths.Root, "template-feed", Path.GetRelativePath(feed, file));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.Copy(file, path);
        }
        var session = bench.Open(LauncherSession.DevelopmentVersion);
        if (installed) Assert.Null((await session.AddTemplateAsync(id, CancellationToken.None)).Problem);
        HeadlessUi.Run(() =>
        {
            var w = new MainWindow(session, null, false) { WorkbenchExe = Path.Combine(bench.Work, "missing.exe") };
            w.Show();
            try
            {
                w.ProjectsHead.Click("새 프로젝트");
                Assert.Equal(installed ? CatalogTemplate.Family(id) : "Classic", SelectedCard(CreationPage(w)));
                var family = CatalogTemplate.Family(id);
                SelectCard(w, family);
                RenderShots.Save(w, installed ? $"installed-{family}" : $"create-{family}");
                var fields = w.GetVisualDescendants().OfType<TextBox>();
                fields.Single(t => t.Name == "WorkName").Text = "여름의 끝";
                fields.Single(t => t.Name == "ParentFolder").Text = bench.Work;
                ClickTemplate(w, "프로젝트 만들기");
                for (int i = 0; i < 600 && w.Screen == Screen.NewProject && !TemplateButton(w, "프로젝트 만들기").IsEnabled; i++)
                    HeadlessUi.Pump(Task.Delay(50));
                Assert.True(w.Screen == Screen.Projects, w.GetVisualDescendants().OfType<TextBlock>()
                    .SingleOrDefault(t => t.Name == "CreationNotice")?.Text);
                var project = session.Project()!.Project!;
                Assert.Equal("여름의 끝", project.Name);
                Assert.Equal(project.Folder, w.ProjectDetails.Tool);
                Assert.Equal(id, project.Template.Id);
                Assert.Equal(id, Assert.Single(session.TemplateList()).Id);
                Assert.Null(session.SelectedPlayer(project).Problem);
                Assert.Empty(bench.Starter.Started);
                Assert.Contains("작업 공간을 열지 못했습니다", w.StatusText);
                if (installed) return;
                RenderShots.Save(w, $"inspector-{family}");
                w.ProjectDetails.Click("프로젝트 리소스");
                HeadlessUi.Pump(w.LoadingResources);
                Assert.Equal(Screen.ProjectResources, w.Screen);
                Assert.Contains("필요한 자료", w.ResourceHead.Buttons);
                var inventory = session.ResourcesFor(project);
                Assert.NotEmpty(inventory.Project);
                Assert.Contains(inventory.Uses, use => use.Role == "템플릿");
                Assert.DoesNotContain(inventory.Uses, use => use.Missing);
                if (id == CatalogTemplate.Classic)
                {
                    Assert.Contains(inventory.Uses, use => use.Role == "배경 음악");
                    Assert.Contains(inventory.Uses, use => use.Role == "효과음");
                    var effect = inventory.Uses.First(u => u.Role == "효과음").Path;
                    var file = Path.Combine(project.Folder, effect);
                    File.Move(file, file + ".bak");
                    try
                    {
                        var missing = session.ResourcesFor(project);
                        Assert.Contains(missing.Uses, u => u.Path == effect && u.Missing && u.Role == "효과음");
                    }
                    finally { File.Move(file + ".bak", file); }
                }
                if (RenderShots.Enabled) HeadlessUi.Pump(Task.Delay(450));
                RenderShots.Save(w, $"resources-{family}");
                w.ResourceHead.Click("필요한 자료");
                RenderShots.Save(w, $"needed-{family}");
                w.ResourceHead.Click("이 프로젝트");
                w.Width = 820;
                w.Height = 520;
                Dispatcher.UIThread.RunJobs();
                HeadlessUi.Pump(w.LoadingResources);
                if (RenderShots.Enabled) HeadlessUi.Pump(Task.Delay(350));
                RenderShots.Save(w, $"resources-small-{family}");
                Assert.True(w.OnKey(Key.Escape, KeyModifiers.None));
                w.ProjectDetails.Click("게임 화면 설정");
                var settings = Assert.Single(w.OwnedWindows);
                RenderShots.Save(settings, $"game-settings-{family}");
                var size = settings.GetVisualDescendants().OfType<Slider>().Single(s => s.Name == "DialogueSize");
                var original = size.Value;
                size.Value = original == size.Maximum ? original - 1 : original + 1;
                Press(settings, "저장");
                Assert.Empty(w.OwnedWindows);
                var updated = session.OpenDialogue(project, session.SelectedPlayer(project)).Document!.Draft;
                Assert.Equal((int)size.Value, updated.Saved.Size);
                Assert.Equal(original, updated.Design.Spec.Size.Default);
            }
            finally { w.Close(); }
        });
    }

    [Fact]
    public void FirstProjectStaysInCreationUntilTheBundledTemplateAndProjectAreReady()
    {
        using Bench bench = new();
        using TempFolder temp = new();
        var session = bench.Open(new(0, 9, 1));
        var zip = BundleClassic(bench, temp);
        HeadlessUi.Run(() =>
        {
            var w = new MainWindow(session, null, false);
            w.Show();
            try
            {
                w.ProjectsHead.Click("새 프로젝트");
                CreationPage(w);
                Assert.Empty(session.TemplateList());
                Assert.Equal("Classic", SelectedCard(w));
                Assert.True(TemplateButton(w, "프로젝트 만들기").IsEnabled);
                Assert.DoesNotContain(w.GetVisualDescendants().OfType<Button>(), b => b.Content as string == "템플릿 둘러보기");
                RenderShots.Save(w, "new-project");
                var fields = w.GetVisualDescendants().OfType<TextBox>();
                var name = fields.Single(t => t.Name == "WorkName");
                var location = fields.Single(t => t.Name == "ParentFolder");
                name.Text = "파도 소리";
                location.Text = bench.Work;
                SelectCard(w, "Cycle");
                Assert.False(TemplateButton(w, "프로젝트 만들기").IsEnabled);
                RenderShots.Save(w, "new-cycle");
                w.Width = 820;
                w.Height = 520;
                SelectCard(w, "Classic");
                Assert.True(w.OnKey(Key.N, KeyModifiers.Control));
                Assert.Equal("파도 소리", name.Text);
                Assert.Equal(bench.Work, location.Text);
                Assert.Empty(session.TemplateList());
                RenderShots.Save(w, "new-project-small");
                EscapeTemplate(w);
                Assert.Equal(Screen.Projects, w.Screen);
                Assert.Empty(session.TemplateList());
                Assert.Empty(session.RecentProjects);

                Assert.True(w.OnKey(Key.N, KeyModifiers.Control));
                CreationPage(w);
                name = fields.Single(t => t.Name == "WorkName");
                location = fields.Single(t => t.Name == "ParentFolder");
                location.Text = bench.Work;
                name.Text = "기존";
                Directory.CreateDirectory(Path.Combine(bench.Work, "기존"));
                void Submit()
                {
                    ClickTemplate(w, "프로젝트 만들기");
                    for (int i = 0; i < 150 && w.Screen == Screen.NewProject && !TemplateButton(w, "프로젝트 만들기").IsEnabled; i++)
                        HeadlessUi.Pump(Task.Delay(20));
                }
                Submit();
                Assert.Empty(session.TemplateList());
                Assert.Contains(w.GetVisualDescendants().OfType<TextBlock>(), t => t.Text?.Contains("같은 이름") == true);
                name.Text = "파도 소리";
                var archive = File.ReadAllBytes(zip);
                File.AppendAllText(zip, "invalid");
                Submit();
                Assert.Empty(session.TemplateList());
                Assert.Equal(Screen.NewProject, w.Screen);
                Assert.Equal("파도 소리", name.Text);
                Assert.Empty(session.RecentProjects);
                File.WriteAllBytes(zip, archive);
                Submit();
                Assert.Equal(Screen.Projects, w.Screen);
                Assert.Equal(CatalogTemplate.Classic, Assert.Single(session.TemplateList()).Id);
                Assert.Equal(Path.Combine(bench.Work, "파도 소리"), Assert.Single(session.RecentProjects));
                Assert.Equal(session.RecentProjects.Single(), w.ProjectDetails.Tool);
                Assert.Empty(bench.Starter.Started);
            }
            finally { w.Close(); }
        });
    }

    [Fact]
    public void BundledTemplateCanBeRemovedAndAddedAgainWithoutLosingTheProject()
    {
        using Bench bench = new();
        using TempFolder temp = new();
        var session = bench.Open(new(0, 9, 1));
        var zip = BundleClassic(bench, temp);
        HeadlessUi.Run(() =>
        {
            var w = new MainWindow(session, null, false);
            w.Show();
            try
            {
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
                w.TemplateHead.Click("이 템플릿으로 만들기…");
                var form = CreationPage(w);
                Assert.Equal("Classic", SelectedCard(form));
                Assert.Equal("1.0.0", ProjectVersion(form).SelectedItem);
                EscapeTemplate(form);
                Assert.Empty(session.RecentProjects);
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
                w.ProjectsHead.Click("새 프로젝트");
                Assert.Equal("Classic", SelectedCard(CreationPage(w)));
                EscapeTemplate(w);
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
            var manager = new MainWindow(session,null,false);
            manager.Show();
            try
            {
                var w = manager;
                void Capture(string name)
                {
                    if (!RenderShots.Enabled) return;
                    HeadlessUi.Pump(Task.Delay(130));
                    RenderShots.Save(w, name);
                }
                Assert.Equal(Screen.Projects, w.Screen);
                w.Nav.Click("템플릿");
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
            }
            finally { manager.Close(); }
        });
    }

    [Fact]
    public void MissingOriginalKeepsReleasesAndDoesNotOfferCreation()
    {
        using Bench bench = new();
        using TempFolder temp = new();
        var session = bench.Open(new(0, 9, 1));
        var path = TemplateFixture.Package(temp, "classic");
        TemplateFixture.EnableEditor(path);
        var game = session.InstallTemplate(path).Package!;
        var item = session.CreateUserTemplate(game, "여름");
        var release = session.PublishTemplate(item);
        HeadlessUi.Run(() =>
        {
            var w = new MainWindow(session, null, false);
            w.Show();
            try
            {
                w.Nav.Click("템플릿");
                w.TemplateHead.Click("내 템플릿");
                w.TemplateHead.Click("설치 관리…");
                Dispatcher.UIThread.RunJobs();
                var dialog = Assert.IsType<TemplateWindow>(w.Templates);
                ClickTemplate(dialog, "설치 제거");
                EscapeTemplate(dialog);
                Assert.Single(session.TemplateList());
                ClickTemplate(dialog, "설치 제거");
                ClickTemplate(dialog, "제거 확인");
                ClickTemplate(dialog, "닫기");
                Assert.Equal(release, Assert.Single(session.Releases(item)));
                Assert.DoesNotContain(w.GetVisualDescendants().OfType<Button>(), b => b.Content is "새 프로젝트…" or "편집본 열기");
                ClickTemplate(w, "원본 찾기");
                HeadlessUi.Pump(w.Templates!.Import(path));
                Dispatcher.UIThread.RunJobs();
                w.TemplateHead.Click("내 템플릿");
                Dispatcher.UIThread.RunJobs();
                Assert.True(TemplateButton(w, "편집본 열기").IsVisible);
                Assert.Equal("v1", Assert.Single(w.GetVisualDescendants().OfType<ComboBox>()).SelectedItem);
            }
            finally { w.Templates?.Close(); w.Close(); }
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
                Assert.Empty(w.TemplateRows);
                Assert.Empty(w.GetVisualDescendants().OfType<ComboBox>());
                RenderShots.Save(w, "l05-draft");
                ClickTemplate(w, "편집본 열기");
                Assert.Empty(w.OwnedWindows);
                Dispatcher.UIThread.RunJobs();
                ClickTemplate(w, "새 버전 확정…");
                ClickTemplate(w.OwnedWindows.Single(), "확정");
                var version = Assert.Single(session.Releases(item));
                ClickTemplate(w, "새 버전 확정…");
                ClickTemplate(w.OwnedWindows.Single(), "확정");
                var picker = Assert.Single(w.GetVisualDescendants().OfType<ComboBox>());
                Assert.Equal("v2", picker.SelectedItem);
                picker.SelectedIndex = 1;
                Assert.Equal("v1", picker.SelectedItem);
                w.TemplateHead.Click("카탈로그");
                Assert.NotEmpty(w.TemplateRows);
                RenderShots.Save(w, "l05-catalog");
                w.TemplateHead.Click("내 템플릿");
                Dispatcher.UIThread.RunJobs();
                Assert.Equal("v1", Assert.Single(w.GetVisualDescendants().OfType<ComboBox>()).SelectedItem);
                RenderShots.Save(w, "l05-library");
                w.Width = 820;
                HeadlessUi.Pump(Task.Delay(80));
                RenderShots.Save(w, "l05-narrow");
                var use = w.GetVisualDescendants().OfType<Button>().Single(b =>
                    Avalonia.Automation.AutomationProperties.GetName(b) == "여름 · 새 프로젝트…");
                use.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                Assert.Equal("v1", ProjectVersion(CreationPage(w)).SelectedItem);
                Assert.Equal("여름", SelectedCard(w));
                EscapeTemplate(w);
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
                var form = CreationPage(w);
                Assert.Equal("Classic", SelectedCard(form));
                Assert.Null(session.Project());
                Dispatcher.UIThread.RunJobs();
                var fields = form.GetVisualDescendants().OfType<TextBox>();
                fields.Single(t => t.Name == "WorkName").Text = "새 방송";
                fields.Single(t => t.Name == "ParentFolder").Text = bench.Work;
                ClickTemplate(form, "프로젝트 만들기");
                for (int i = 0; i < 100 && w.Screen == Screen.NewProject; i++) HeadlessUi.Pump(Task.Delay(30));
                Assert.Equal(Path.Combine(bench.Work, "새 방송"), session.Project()!.Project!.Folder);
                Assert.Equal(Path.Combine(bench.Work, "새 방송", "story"), session.Workbench()!.Current!.Folder);
                Assert.Empty(bench.Starter.Started);
                Assert.Equal(Screen.Projects, w.Screen);
            }
            finally { w.Templates?.Close(); w.Close(); }
        });
    }
}
