using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Kl.Core;
using Kl.Core.Tests;

namespace Kl.App.Tests;

public sealed partial class ProjectWindowTests
{
    private static Button MaterialButton(Window w, string name) => Assert.Single(w.GetVisualDescendants()
        .OfType<Button>(), b => AutomationProperties.GetName(b) == name);

    private static void ClickMaterial(Window w, string name)
    {
        var button = MaterialButton(w, name);
        Assert.True(button.IsEnabled);
        button.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
    }

    [Theory]
    [InlineData(1280, 800)]
    [InlineData(820, 520)]
    public void BasicMaterialsCanBeBrowsedWithoutAProject(int width, int height)
    {
        using Bench bench = new();
        var session = bench.Open();
        HeadlessUi.Run(() =>
        {
            var w = new MainWindow(session, null, false) { Width = width, Height = height };
            w.Show();
            try
            {
                w.Nav.Click("소재 폴더");
                HeadlessUi.Pump(w.LoadingMaterials);
                Assert.Equal(Screen.Materials, w.Screen);
                Assert.DoesNotContain(w.GetVisualDescendants().OfType<Button>(), b =>
                    b.Content as string is "파일 가져오기" or "패키지 열기…" or "보관함에서 조합…");
                ClickMaterial(w, "도서관");
                RenderShots.Save(w, $"materials-{width}");
                ClickMaterial(w, "도서관 확대");
                var preview = Assert.Single(w.OwnedWindows);
                Assert.Equal("도서관", preview.Title);
                ClickMaterial(preview, "다음 스크린샷");
                Assert.Equal("카페", preview.Title);
                Press(preview, "닫기");
                ClickMaterial(w, "도서관 파일 위치 열기");
                Assert.Empty(w.OwnedWindows);
                Press(w, "폴더 열기");
                Assert.Contains(MaterialFolder.BundledPath, bench.Starter.Opened);
                w.MaterialSearch.Text = "야외";
                Dispatcher.UIThread.RunJobs();
                Assert.Equal("선택됨", AutomationProperties.GetItemStatus(MaterialButton(w, "항구")));
                w.MaterialSearch.Text = "no results";
                Dispatcher.UIThread.RunJobs();
                Press(w, "검색 지우기");
                ClickMaterial(w, "BGM");
                MaterialButton(w, "파도와 피아노 미리 듣기");
                RenderShots.Save(w, $"music-{width}");
                ClickMaterial(w, "효과음");
                MaterialButton(w, "마이크 켜기 미리 듣기");
                Assert.DoesNotContain(w.GetVisualDescendants().OfType<Button>(), b =>
                    b.Content as string is "프로젝트에 추가…" or "세트 추가 (3)…");
                Assert.Empty(session.RecentProjects);
            }
            finally { w.Close(); }
        });
    }

    [Theory]
    [InlineData(1280, 800)]
    [InlineData(820, 520)]
    public void ConnectedFoldersBrowseTheOriginalsWithoutChangingTheProject(int width, int height)
    {
        using Bench bench = new();
        var session = bench.Open();
        string project = FakeProject.Make(bench.Work, "paper", "사흘의 기록");
        session.OpenProject(project);
        var root = Directory.CreateDirectory(Path.Combine(bench.Work, "여름 풍경")).FullName;
        var sub = Directory.CreateDirectory(Path.Combine(root, "해 질 녘")).FullName;
        var path = Path.Combine(sub, "항구의 저녁.png");
        var bundled = BasicMaterial.ReadCatalog().Items;
        File.Copy(bundled.First(i => i.Category == "배경").File.FilePath, path);
        File.Copy(bundled.First(i => i.Duration != null).File.FilePath, Path.Combine(root, "파도.wav"));
        var before = Directory.GetFiles(project, "*", SearchOption.AllDirectories);
        HeadlessUi.Run(() =>
        {
            var w = new MainWindow(session, null, false) { Width = width, Height = height };
            w.Show();
            try
            {
                w.Nav.Click("소재 폴더");
                w.ConnectMaterials([root, root + Path.DirectorySeparatorChar]);
                HeadlessUi.Pump(w.LoadingMaterials);
                Assert.Equal(root, Assert.Single(bench.Open().MaterialFolders));
                w.MaterialSearch.Text = "해 질 녘";
                Dispatcher.UIThread.RunJobs();
                ClickMaterial(w, "항구의 저녁");
                if (RenderShots.Enabled)
                {
                    // 첫 렌더에서 Loaded가 발생하고 파일을 비동기로 읽기 시작한다.
                    using var initial = w.CaptureRenderedFrame();
                    for (int i = 0; i < 100 && w.GetVisualDescendants().OfType<Image>().Count(x => x.Source != null) < 2; i++)
                        HeadlessUi.Pump(Task.Delay(20));
                    Assert.Equal(2, w.GetVisualDescendants().OfType<Image>().Count(x => x.Source != null));
                }
                RenderShots.Save(w, $"linked-materials-{width}");
                ClickMaterial(w, "항구의 저녁 파일 위치 열기");
                if (OperatingSystem.IsWindows())
                    Assert.Equal(new[] { "/select,", path }, Assert.Single(bench.Starter.Arguments));
                Press(w, "폴더 열기");
                Assert.Contains(root, bench.Starter.Opened);
                ClickMaterial(w, "소리");
                MaterialButton(w, "파도 미리 듣기");
                var box = w.GetVisualDescendants().OfType<ComboBox>().Single();
                box.SelectedIndex = 0;
                HeadlessUi.Pump(w.LoadingMaterials);
                MaterialButton(w, "도서관");
                w.GetVisualDescendants().OfType<ComboBox>().Single().SelectedIndex = 1;
                HeadlessUi.Pump(w.LoadingMaterials);
                MaterialButton(w, "항구의 저녁");
                File.Move(path, Path.Combine(sub, "다른 이름.png"));
                Assert.True(w.OnKey(Key.F5, KeyModifiers.None));
                HeadlessUi.Pump(w.LoadingMaterials);
                MaterialButton(w, "다른 이름");
                Press(w, "연결 해제");
                HeadlessUi.Pump(w.LoadingMaterials);
                Assert.Empty(bench.Open().MaterialFolders);
                Assert.True(File.Exists(Path.Combine(sub, "다른 이름.png")));
                Assert.Equal(project, Assert.Single(session.RecentProjects));
                Assert.Equal(before, Directory.GetFiles(project, "*", SearchOption.AllDirectories));
                Assert.Empty(session.LibraryContents().Items);
            }
            finally { w.Close(); }
        });
    }

    [Fact]
    public void BasicMaterialPlaybackStopsOnSwitchEscapeAndNavigation()
    {
        using Bench bench = new();
        var session = bench.Open();
        HeadlessUi.Run(() =>
        {
            var played = new List<string?>();
            var w = new MainWindow(session, null, false)
            {
                PlayMaterial = path => { played.Add(Path.GetFileName(path)); return true; }
            };
            w.Show();
            try
            {
                w.Nav.Click("소재 폴더");
                HeadlessUi.Pump(w.LoadingMaterials);
                ClickMaterial(w, "BGM");
                ClickMaterial(w, "파도와 피아노 미리 듣기");
                MaterialButton(w, "파도와 피아노 정지");
                ClickMaterial(w, "밀물 미리 듣기");
                Assert.True(w.OnKey(Key.Escape, KeyModifiers.None));
                ClickMaterial(w, "답장이 왔어요 미리 듣기");
                ClickMaterial(w, "효과음");
                ClickMaterial(w, "책장 넘기기 미리 듣기");
                w.Nav.Click("프로젝트");
                Assert.Equal(new string?[] { "shore.wav", null, "tide.wav", null, "reply.wav", null, "page.wav", null }, played);
            }
            finally { w.Close(); }
        });
    }

    [Fact]
    public void BasicMaterialCatalogueIsSelfContained()
    {
        var catalog = BasicMaterial.ReadCatalog();
        Assert.Empty(catalog.Problems);
        Assert.Equal(3, catalog.Items.Count(i => i.Category == "배경" && i.Size == "1672 × 941"));
        Assert.Equal(6, catalog.Items.Count(i => i.Duration > TimeSpan.Zero));
        Assert.Equal(24, catalog.Items.Single(i => i.File.Name == "shore").Duration!.Value.TotalSeconds);
        Assert.All(catalog.Items, item => Assert.Contains(item.File.Kind, new[] { "배경", "소리", "이모지", "컷인", "팝업" }));
    }
}
