#if K05_ASSETS
using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Kl.Core.Tests;
using Sa.App;
using Sa.Core;

namespace Kl.App.Tests;

public sealed partial class ProjectWindowTests
{
    private sealed class Scripts : IScriptQuery
    {
        public int Queries;
        public ScriptMatch Ask(string project)
        {
            Interlocked.Increment(ref Queries);
            return ScriptMatch.Of([], []);
        }
    }

    private static string PortraitProject(string parent, string folder)
    {
        var root = FakeProject.Make(parent, folder);
        foreach (var key in new[] { "aria", "mira" })
        {
            var dir = Directory.CreateDirectory(Path.Combine(root, "assets", "portraits", key, "a"));
            File.WriteAllText(Path.Combine(dir.Parent!.FullName, "character.json"),
                """{"format":"ked-character/1","scale":1,"offset":[0,0],"extra":23}""");
            foreach (string code in new[] { "06", "12" })
                File.WriteAllBytes(Path.Combine(dir.FullName, code + ".png"), Convert.FromBase64String(
                    "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII="));
        }
        return root;
    }

    private static void Layout(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
    }

    private static AssetsView Body(Window window)
    {
        Layout(window);
        var view = Assert.Single(window.GetVisualDescendants().OfType<AssetsView>());
        Assert.Same(window, TopLevel.GetTopLevel(view));
        Assert.True(view.Bounds.Width > 600 && view.Bounds.Height > 300);
        return view;
    }

    private static ComboBox Faces(AssetsView view) =>
        view.GetVisualDescendants().OfType<ComboBox>().Single(b => b.Items.OfType<string>().Contains("12"));

    private static void Choose(Window window)
    {
        var view = Body(window);
        view.GetVisualDescendants().OfType<ListBoxItem>().Single(i => i.Tag as string == "mira").IsSelected = true;
        Layout(window);
        Faces(view).SelectedItem = "12";
        Layout(window);
    }

    private static void Rename(Window window, string expected, string value)
    {
        var view = Body(window);
        var palette = view.GetVisualDescendants().OfType<DockPanel>().Single(p => p.Name == "FacePalette");
        Assert.True(palette.GetVisualAncestors().OfType<DockPanel>().First(p => p.Focusable).Focus());
        window.KeyPress(Key.F2, RawInputModifiers.None, PhysicalKey.F2, null);
        Layout(window);
        var box = Assert.IsType<TextBox>(window.FocusManager!.GetFocusedElement());
        Assert.Equal("표정 이름", box.PlaceholderText);
        Assert.Equal(expected, box.Text);
        window.KeyTextInput(value);
        Layout(window);
        Assert.Equal(value, box.Text);
    }

    private static void CheckName(string root, string name)
    {
        var file = Path.Combine(root, "assets", "portraits", "mira", "character.json");
        using var stream = File.Open(file, FileMode.Open, FileAccess.Read, FileShare.None);
        using var json = JsonDocument.Parse(stream);
        Assert.Equal(name, json.RootElement.GetProperty("expressions").GetProperty("12").GetString());
        Assert.Equal(23, json.RootElement.GetProperty("extra").GetInt32());
    }

    [Fact]
    public void 다른_작품에_기록하지_않고_열기_실패_뒤_다시_시도한다()
    {
        using Bench bench = new();
        var session = bench.Open();
        var one = PortraitProject(bench.Work, "첫째");
        var two = PortraitProject(bench.Work, "둘째");
        var secondFile = Path.Combine(two, "assets", "portraits", "mira", "character.json");
        var before = File.ReadAllBytes(secondFile);
        var scripts = new Scripts();
        HeadlessUi.Run(() =>
        {
            var host = new MainWindow(session, null, false);
            host.Show();
            try
            {
                Assert.False(host.Nav.IsEnabled("리소스"));
                host.OpenProjectFolder(one);
                host.CreateAssets = p => AssetsView.ForProject(p, scripts);
                host.Nav.Click("리소스");
                Choose(host);
                var first = Body(host);
                Rename(host, "", "첫째만");
                host.OpenProjectFolder(two);
                Assert.Null(TopLevel.GetTopLevel(first));
                CheckName(one, "첫째만");

                host.CreateAssets = _ => throw new FileNotFoundException("화면 없음");
                host.Nav.Click("리소스");
                Layout(host);
                Assert.Contains(host.GetVisualDescendants().OfType<TextBlock>(), t => t.Text?.Contains("화면 없음") == true);
                host.Nav.Click("프로젝트");
                Assert.Equal(Screen.Projects, host.Screen);
                host.CreateAssets = p => AssetsView.ForProject(p, scripts);
                host.Nav.Click("리소스");
                Choose(host);
                Assert.NotSame(first, Body(host));
                Assert.Equal(before, File.ReadAllBytes(secondFile));
            }
            finally { host.Close(); }
            Assert.Equal(before, File.ReadAllBytes(secondFile));
        });
    }

    [Fact]
    public void 인물과_표정을_복원하고_독립판에서_같은_파일을_고친다()
    {
        using Bench bench = new();
        var session = bench.Open();
        var root = PortraitProject(bench.Work, "한글");
        session.OpenProject(root);
        var scripts = new Scripts();
        HeadlessUi.Run(() =>
        {
            var host = new MainWindow(session, null, false) { CreateAssets = p => AssetsView.ForProject(p, scripts) };
            host.Show();
            try
            {
                host.Nav.Click("리소스");
                Choose(host);
                var view = Body(host);
                var list = view.GetVisualDescendants().OfType<ListBoxItem>().Single(i => i.Tag as string == "mira");
                host.Width = 950;
                Layout(host);
                Assert.True(host.IsNarrow);
                host.Width = 1440;
                host.Height = 900;
                Layout(host);
                Assert.Same(view, Body(host));
                host.KeyPress(Key.K, RawInputModifiers.Control, PhysicalKey.K, null);
                Layout(host);
                Assert.Single(view.GetVisualDescendants().OfType<TextBox>(), t => t.Name == "GlobalQuery");
                host.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
                Layout(host);
                Assert.DoesNotContain(view.GetVisualDescendants().OfType<TextBox>(), t => t.Name == "GlobalQuery");
                Rename(host, "", "놀람");
                host.Nav.Click("프로젝트");
                Layout(host);
                Assert.Null(TopLevel.GetTopLevel(view));
                host.Nav.Click("리소스");
                Assert.Same(view, Body(host));
                Assert.True(list.IsSelected);
                Assert.Equal("12", Faces(view).SelectedItem);
                Assert.Equal(1, scripts.Queries);
                RenderShots.Save(host, "K05-Tab");
                host.KeyPress(Key.F11, RawInputModifiers.None, PhysicalKey.F11, null);
                Layout(host);
                Assert.False(list.IsEffectivelyVisible);
                host.KeyPress(Key.F11, RawInputModifiers.None, PhysicalKey.F11, null);
                Layout(host);
                Assert.True(list.IsEffectivelyVisible);
            }
            finally { host.Close(); }
            CheckName(root, "놀람");
            var standalone = new Sa.App.MainWindow(root, scripts);
            standalone.Show();
            try
            {
                Choose(standalone);
                RenderShots.Save(standalone, "K05-Standalone");
                Rename(standalone, "놀람", "미소");
            }
            finally { standalone.Close(); }
            CheckName(root, "미소");
        });
    }

    [Fact]
    public void 열_번_돌아오고_작품을_닫아도_감시와_키가_겹치지_않는다()
    {
        using Bench bench = new();
        var session = bench.Open();
        var root = PortraitProject(bench.Work, "반복");
        var scripts = new Scripts();
        HeadlessUi.Run(() =>
        {
            var host = new MainWindow(session, null, false) { CreateAssets = p => AssetsView.ForProject(p, scripts) };
            host.Show();
            try
            {
                for (int i = 1; i <= 10; i++)
                {
                    session.OpenProject(root);
                    host.Go(Screen.Workbench);
                    host.Nav.Click("리소스");
                    Choose(host);
                    var view = Body(host);
                    Rename(host, i == 1 ? "" : $"표정{i-1}", $"표정{i}");
                    host.Nav.Click("프로젝트");
                    Layout(host);
                    host.KeyPress(Key.K, RawInputModifiers.Control, PhysicalKey.K, null);
                    host.Nav.Click("리소스");
                    Assert.Same(view, Body(host));
                    Assert.DoesNotContain(view.GetVisualDescendants().OfType<TextBox>(), t => t.Name == "GlobalQuery");
                    Assert.Equal("12", Faces(view).SelectedItem);
                    Assert.True(view.IsKeyboardFocusWithin);
                    session.ForgetProject(root);
                    host.Go(Screen.Projects);
                    Layout(host);
                    Assert.Null(TopLevel.GetTopLevel(view));
                    CheckName(root, $"표정{i}");
                    Assert.Equal(i, scripts.Queries);
                }
            }
            finally { host.Close(); }
        });
    }
}
#endif
