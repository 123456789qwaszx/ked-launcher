using Avalonia;
using Avalonia.Input;
using Avalonia.Platform.Storage;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Kl.Core;
using Kl.Core.Tests;

namespace Kl.App.Tests;

public sealed partial class ProjectWindowTests
{
    private static string[] MediaFiles(Bench bench)
    {
        var files = new[] { "sea.png", "sky.PNG", "sun.png", "rain.wav", "bell.WAV" }
            .Select(n => Path.Combine(bench.Work, n)).ToArray();
        var png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=");
        var wave = Convert.FromHexString("524946462600000057415645666D74201000000001000100401F0000803E00000200100064617461020000000000");
        foreach (var file in files) File.WriteAllBytes(file, file.EndsWith("png", StringComparison.OrdinalIgnoreCase) ? png : wave);
        return files;
    }

    private static ContentRegistration Review(MainWindow window, params string[] files)
    {
        window.OpenFiles(files);
        var dialog = Assert.IsType<ContentRegistration>(Assert.Single(window.OwnedWindows));
        HeadlessUi.Pump(dialog.ReviewTask);
        return dialog;
    }

    [Fact]
    public void PortraitPreviewKeepsNumberAcrossOutfitsAndClearsMissingImage()
    {
        using Bench bench = new();
        var session = bench.Open();
        string source = FakeProject.Make(bench.Work, "source");
        string actor = Path.Combine(source, "assets/portraits/mina");
        var png = MediaFiles(bench)[0];
        foreach (string file in new[] { "a/02.png", "a/03.png", "b/03.png" })
        {
            string path = Path.Combine(actor, file);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.Copy(png, path);
        }
        File.WriteAllText(Path.Combine(actor, "character.json"),
            """{"format":"ked-character/1","expressions":{"03":"놀람"}}""");
        HeadlessUi.Run(() =>
        {
            var w = new MainWindow(session, null, false);
            w.Show();
            try
            {
                OpenMaterials(w);
                w.OpenLibrarySource(source);
                Assert.Single(w.LibraryRows).Open();
                ComboBox? Picker(string name) => w.GetVisualDescendants().OfType<ComboBox>()
                    .SingleOrDefault(b => b.Name == name && b.ItemCount > 0 && b.IsEffectivelyVisible);
                for (int i = 0; i < 80 && Picker("PortraitFace") == null; i++)
                    HeadlessUi.Pump(Task.Delay(25));
                var face = Assert.IsType<ComboBox>(Picker("PortraitFace"));
                Assert.Equal("02", face.SelectedItem);
                face.SelectedIndex = 1;
                Picker("PortraitOutfit")!.SelectedIndex = 1;
                Assert.Equal("03 · 놀람", face.SelectedItem);
                face.SelectedIndex = 0;
                HeadlessUi.Pump(Task.Delay(60));
                Assert.Contains(w.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "의상 b에 02번 그림이 없습니다.");
                Assert.Null(w.GetVisualDescendants().OfType<Image>().Single(i => i.Name == "PortraitImage").Source);
                RenderShots.Save(w, "r07-gap");
            }
            finally { w.Close(); }
        });
    }

    [Fact]
    public void BatchLibraryDropOpensOneReviewAndCancellationWritesNothing()
    {
        using Bench bench = new();
        var files = MediaFiles(bench);
        var session = bench.Open();
        HeadlessUi.Run(() =>
        {
            var w = new MainWindow(session, null, false);
            w.Show();
            try
            {
                OpenMaterials(w);
                Dispatcher.UIThread.RunJobs();
                using var data = new DataTransfer();
                foreach (string path in files)
                {
                    var file = w.StorageProvider.TryGetFileFromPathAsync(new Uri(path)).GetAwaiter().GetResult();
                    Assert.NotNull(file);
                    data.Add(DataTransferItem.CreateFile(file));
                }
                var area = w.LibrarySearch;
                var args = new DragEventArgs(DragDrop.DropEvent, data, area, new Point(2,2), KeyModifiers.None);
                area.RaiseEvent(args);
                Assert.True(args.Handled);
                var dialog = Assert.IsType<ContentRegistration>(Assert.Single(w.OwnedWindows));
                HeadlessUi.Pump(dialog.ReviewTask);
                Assert.Equal(5, dialog.GetVisualDescendants().OfType<TextBox>().Count(t => AutomationProperties.GetName(t) == "저장 이름"));
                Press(dialog, "취소");
                Assert.Empty(session.LibraryContents().Items);
            }
            finally { w.Close(); }
        });
    }

    [Fact]
    public void BatchLibraryFiltersSelectionAndReusesMediaAfterRestart()
    {
        using Bench bench = new();
        var files = MediaFiles(bench);
        var session = bench.Open();
        HeadlessUi.Run(() =>
        {
            var w = new MainWindow(session, null, false);
            w.Show();
            try
            {
                OpenMaterials(w);
                var d = Review(w, files);
                Assert.Contains(d.GetVisualDescendants().OfType<TextBlock>(), t => t.Text?.Contains("인물 → 새 인물") == true);
                var combos = d.GetVisualDescendants().OfType<ComboBox>().ToArray();
                var all = combos.Single(b => AutomationProperties.GetName(b) == "PNG 일괄 종류");
                var kinds = combos.Where(b => b != all).ToArray();
                Assert.All(kinds, b => Assert.DoesNotContain("인물", b.Items.Cast<string>()));
                all.SelectedItem = "팝업";
                Press(d, "모든 PNG에 적용");
                Assert.Equal(new[] { "팝업", "팝업", "팝업", "소리", "소리" }, kinds.Select(k => k.SelectedItem));
                all.SelectedItem = "배경";
                Press(d, "모든 PNG에 적용");
                Assert.DoesNotContain(d.GetVisualDescendants().OfType<RadioButton>(), r => r.Content is "현재 작품");
                RenderShots.Save(d, "r06-batch");
                var button = FindButton(d, "보관함에 담기");
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                HeadlessUi.Pump(w.LibraryTask);
                Assert.Equal(5, session.LibraryContents().Items.Count);
                Assert.Empty(session.RecentProjects);
                Assert.Contains("성공 5", w.StatusText);
            }
            finally { w.Close(); }
        });

        session = bench.Open();
        var stored = Directory.GetFiles(bench.Paths.LibraryDirectory).ToDictionary(p => p, File.ReadAllBytes);
        foreach (var title in new[] { "작품 하나", "작품 둘" })
        {
            var folder = FakeProject.Make(bench.Work, title);
            session.OpenProject(folder);
            HeadlessUi.Run(() =>
            {
                var w = new MainWindow(session, null, false);
                w.Show();
                try
                {
                    OpenMaterials(w);
                    Dispatcher.UIThread.RunJobs();
                    CheckBox Check(string name) => w.GetVisualDescendants().OfType<CheckBox>()
                        .Single(c => AutomationProperties.GetName(c)?.Contains(name) == true);
                    Check("sun.png").IsChecked = true;
                    var filter = w.GetVisualDescendants().OfType<ComboBox>().Single(c => AutomationProperties.GetName(c) == "종류 필터");
                    filter.SelectedItem = "소리";
                    w.LibrarySearch.Text = "rain";
                    Dispatcher.UIThread.RunJobs();
                    Assert.Single(w.LibraryRows);
                    Assert.False(w.LibraryHead.IsEnabled("선택 항목 복사"));
                    Check("rain.wav").IsChecked = true;
                    filter.SelectedIndex = 0;
                    w.LibrarySearch.Text = "";
                    Dispatcher.UIThread.RunJobs();
                    Assert.False(Check("sun.png").IsChecked);
                    Check("sea.png").IsChecked = true;
                    Assert.Contains(w.LibraryHead.Lines, line => line.Contains("선택 2개"));
                    RenderShots.Save(w, "r06-selection");
                    w.LibraryHead.Click("선택 항목 복사");
                    HeadlessUi.Pump(w.LibraryTask);
                    Assert.Contains("성공 2", w.StatusText);
                    Assert.Equal(File.ReadAllBytes(files[0]), File.ReadAllBytes(Path.Combine(folder,"assets/backgrounds/sea.png")));
                    Assert.Equal(File.ReadAllBytes(files[3]), File.ReadAllBytes(Path.Combine(folder,"assets/audio/rain.wav")));
                    Assert.False(File.Exists(Path.Combine(folder,"assets/backgrounds/sun.png")));
                    Check("sea.png").IsChecked = true;
                    Check("sky.png").IsChecked = true;
                    w.LibraryHead.Click("선택 항목 복사");
                    HeadlessUi.Pump(w.LibraryTask);
                    Assert.Contains("성공 1 · 건너뜀 1", w.StatusText);
                    Assert.True(Check("sea.png").IsChecked);
                    Assert.False(Check("sky.png").IsChecked);
                }
                finally { w.Close(); }
            });
        }
        Assert.All(stored, p => Assert.Equal(p.Value, File.ReadAllBytes(p.Key)));
    }

    [Fact]
    public void BatchLibraryPartialRetryRejectsChangedInputAndChangedDestination()
    {
        using Bench bench = new();
        var session = bench.Open();
        var files = MediaFiles(bench);
        var first = FakeProject.Make(bench.Work, "first");
        var second = FakeProject.Make(bench.Work, "second");
        session.OpenProject(first);
        HeadlessUi.Run(() =>
        {
            var w = new MainWindow(session, null, false);
            w.Show();
            try
            {
                OpenMaterials(w);
                var bad = Path.Combine(bench.Work, "bad.png");
                File.WriteAllText(bad, "bad");
                var mixed = Review(w, files[0], files[0], bad, "bad.jpg", "x.kedpack", "x.vnproject.json");
                Press(mixed, "보관함에 담기");
                HeadlessUi.Pump(w.LibraryTask);
                Assert.Contains("성공 1 · 건너뜀 1 · 실패 4", mixed.Error);
                Assert.Single(session.LibraryContents().Items);
                Press(mixed, "닫기");
                var dialog = Review(w, files);
                void ToProject(ContentRegistration d)
                {
                    d.GetVisualDescendants().OfType<RadioButton>().Single(r => r.Content is "현재 작품").IsChecked = true;
                    Dispatcher.UIThread.RunJobs();
                }
                ToProject(dialog);
                var original = File.ReadAllBytes(files[0]);
                var changed = original.ToArray();
                changed[^1] ^= 1;
                File.WriteAllBytes(files[0], changed);
                var collision = Path.Combine(first, "assets/backgrounds/sky.png");
                Directory.CreateDirectory(Path.GetDirectoryName(collision)!);
                File.WriteAllText(collision, "기존");
                Press(dialog, "이 작품에 복사");
                HeadlessUi.Pump(w.LibraryTask);
                Assert.Contains("성공 3 · 건너뜀 1 · 실패 1", dialog.Error);
                Assert.Equal("기존", File.ReadAllText(collision));
                Assert.False(File.Exists(Path.Combine(first,"assets/backgrounds/sea.png")));
                Assert.Equal(2, dialog.GetVisualDescendants().OfType<TextBox>().Count(t => AutomationProperties.GetName(t) == "저장 이름"));
                File.WriteAllBytes(files[0], original);
                dialog.GetVisualDescendants().OfType<TextBox>().Single(t => t.Text == "sky").Text = "sky2";
                Press(dialog, "다시 확인");
                HeadlessUi.Pump(dialog.ReviewTask);
                Press(dialog, "이 작품에 복사");
                HeadlessUi.Pump(w.LibraryTask);
                Assert.Contains("성공 2", w.StatusText);
                Assert.True(File.Exists(Path.Combine(first,"assets/backgrounds/sky2.png")));
                Assert.Single(session.LibraryContents().Items);
                var next = Review(w, bad, files[0]);
                next.GetVisualDescendants().OfType<TextBox>().Single(t => t.Text == "sea").Text = "another";
                ToProject(next);
                session.OpenProject(second);
                Press(next, "이 작품에 복사");
                HeadlessUi.Pump(w.LibraryTask);
                Assert.Contains("실패 2", next.Error);
                Assert.All(new[] {first,second}, p => Assert.False(File.Exists(Path.Combine(p,"assets/backgrounds/another.png"))));
                Press(next, "닫기");
                Assert.Empty(Directory.GetFiles(bench.Paths.LibraryDirectory,"*.part"));
            }
            finally { w.Close(); }
        });
    }
}
