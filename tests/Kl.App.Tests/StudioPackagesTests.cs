#if K05_MODULES
using Avalonia.Controls;
using Avalonia.VisualTree;
using Ked.Studio.Contract;
using Kl.Core.Tests;

namespace Kl.App.Tests;

public sealed partial class ProjectWindowTests
{
    [Fact]
    public void 설치_폴더에_둔_DLL은_패키지로_열지_않고_재시도를_제공한다()
    {
        using Bench bench = new();
        var session = bench.Open();
        var root = FakeProject.Make(bench.Work, "draft");
        session.OpenProject(root);
        var folder = Directory.CreateDirectory(Path.Combine(bench.Work, "studio")).FullName;
        File.WriteAllBytes(Path.Combine(folder, "KedStoryAssets.dll"), [0, 1, 2]);
        HeadlessUi.Run(() =>
        {
            var window = new MainWindow(session, null, false) { Packages = new StudioPackages(folder) };
            window.Show();
            try
            {
                window.Nav.Click("리소스");
                window.UpdateLayout();
                Assert.Null(window.ActiveView);
                Assert.Contains(window.GetVisualDescendants().OfType<Button>(), b => b.Content as string == "다시 시도");
                Assert.Contains(window.GetVisualDescendants().OfType<Button>(), b => b.Content as string == "독립 실행");
                Assert.True(window.OnKey(Avalonia.Input.Key.Left, Avalonia.Input.KeyModifiers.Alt));
                Assert.Equal(Screen.Projects, window.Screen);
                Assert.True(window.Nav.IsEnabled("연출"));
                Assert.True(window.Nav.IsEnabled("스토리"));
            }
            finally { window.Close(); }
        });
    }

    [Fact]
    public void 손상된_후보와_보관판은_개봉하지_않고_보존한다()
    {
        using Bench bench = new();
        var store = new StudioPackages(bench.Work);
        var path = Path.Combine(bench.Work, "Assets.good.zip");
        File.WriteAllBytes(path, [0, 1]);
        File.WriteAllBytes(Path.Combine(bench.Work, "Assets.zip"), [0, 2]);
        bool mounted = false;
        var error = Assert.Throws<InvalidDataException>(() => store.Mount(Tool.Assets, (_, _) => mounted = true));
        Assert.Contains("검증 실패", error.Message);
        Assert.False(mounted);
        Assert.Equal(new byte[] { 0, 1 }, File.ReadAllBytes(path));
    }

    [Theory]
    [InlineData("..")]
    [InlineData("../a")]
    [InlineData("a/b")]
    [InlineData(@"a\b")]
    [InlineData("X:")]
    public void 이야기_ID는_한_폴더만_가리킨다(string story)
    {
        var project = new Project("root", story);
        Assert.Throws<InvalidDataException>(() => project.StoryFolder);
    }
}
#endif
