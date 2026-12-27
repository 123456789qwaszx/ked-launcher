using Avalonia.Automation;
using Avalonia.Controls;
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
                w.Nav.Click("기본 소재");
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
                Press(w, "프로젝트에 추가…");
                var dialog = Assert.Single(w.OwnedWindows);
                Assert.True(FindButton(dialog, "프로젝트로 이동").IsEnabled);
                Press(dialog, "취소");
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
                ClickMaterial(w, "감정표현");
                ClickMaterial(w, "화면 효과");
                Assert.Empty(session.RecentProjects);
            }
            finally { w.Close(); }
        });
    }

    [Fact]
    public void BasicMaterialSetGoesOnlyToConfirmedProjectAndDoesNotOverwriteOrSwitch()
    {
        using Bench bench = new();
        var session = bench.Open();
        var target = FakeProject.Make(bench.Work, "paper", "사흘의 기록");
        var open = FakeProject.Make(bench.Work, "summer", "여름의 끝");
        var folder = Directory.CreateDirectory(Path.Combine(target, "assets", "backgrounds")).FullName;
        File.WriteAllText(Path.Combine(folder, "cafe.png"), "original");
        session.OpenProject(target);
        session.OpenProject(open);
        HeadlessUi.Run(() =>
        {
            var w = new MainWindow(session, null, false);
            w.Show();
            try
            {
                w.OnKey(Key.Down, KeyModifiers.None);
                Assert.Equal(target, w.ProjectDetails.Tool);
                w.Nav.Click("기본 소재");
                HeadlessUi.Pump(w.LoadingMaterials);
                RenderShots.Save(w, "materials-project");
                Press(w, "세트 추가 (3)…");
                var dialog = Assert.Single(w.OwnedWindows);
                Assert.Equal("사흘의 기록", dialog.GetVisualDescendants().OfType<ComboBox>().Single().SelectedItem);
                RenderShots.Save(dialog, "materials-target");
                Press(dialog, "추가");
                HeadlessUi.Pump(w.AddingMaterials);
                Assert.Contains("2개 추가", w.StatusText);
                Assert.Contains("1개 건너뜀", w.StatusText);
                Assert.Equal("original", File.ReadAllText(Path.Combine(folder, "cafe.png")));
                Assert.True(File.Exists(Path.Combine(folder, "harbor.png")));
                Assert.True(File.Exists(Path.Combine(folder, "library.png")));
                Assert.False(File.Exists(Path.Combine(open, "assets", "backgrounds", "harbor.png")));
                Assert.Equal(open, session.Project()!.Project!.Folder);
                Assert.Equal(new[] { open, target }, session.RecentProjects);
                Press(w, "프로젝트에 추가…");
                dialog = Assert.Single(w.OwnedWindows);
                Assert.False(FindButton(dialog, "추가").IsEnabled);
                Press(dialog, "취소");
                ClickMaterial(w, "BGM");
                ClickMaterial(w, "밀물 프로젝트에 추가");
                dialog = Assert.Single(w.OwnedWindows);
                dialog.GetVisualDescendants().OfType<ComboBox>().Single().SelectedIndex = 0;
                Press(dialog, "추가");
                HeadlessUi.Pump(w.AddingMaterials);
                Assert.True(File.Exists(Path.Combine(open, "assets", "audio", "tide.wav")));
                Assert.False(File.Exists(Path.Combine(target, "assets", "audio", "tide.wav")));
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
                w.Nav.Click("기본 소재");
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
