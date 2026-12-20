#if K05_MODULES
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Kl.Core.Tests;

namespace Kl.App.Tests;

public sealed partial class ProjectWindowTests
{
    [Fact]
    public async Task 묶음판에서_게임을_다시_켜지_않고_같은_편집_탭에_복귀한다()
    {
        using Bench bench = new();
        var session = bench.Open();
        await bench.InstallAsync(session, Player, "Player", "0.6.0");
        StarterFixture.Prepare(bench.Paths, Player);
        Directory.CreateDirectory(Path.Combine(bench.Paths.Root, "studio"));
        File.WriteAllText(Path.Combine(bench.Paths.Root, "studio", "first-sample"), "1");
        string root = session.CreateStarter(bench.Work, "내 작품", Kl.Core.LauncherSession.StarterPlayer).Project!.Folder;
        session.OpenProject(root);
        HeadlessUi.Run(() =>
        {
            var w = new MainWindow(session, null, false) { Packages = new TestPackages() };
            w.Show();
            try
            {
                Button Game() => w.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "GameCommand");
                Assert.Equal("게임 실행", Game().Content);
                Game().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.Equal("게임 창 보기", Game().Content);
                foreach (var name in new[] { "스토리", "리소스", "연출" })
                {
                    w.ToolRow.Click(name);
                    var tab = Assert.IsType<TestTab>(w.ActiveView);
                    tab.Input.Text = name;
                    w.Nav.Click("게임");
                    w.UpdateLayout();
                    w.Nav.Click(name);
                    Assert.Same(tab, w.ActiveView);
                    Assert.Equal(name, tab.Input.Text);
                    w.Nav.Click("게임");
                    w.UpdateLayout();
                }
                Game().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.Contains("Alt+Tab", w.StatusText);
                Assert.Equal(new[] { "--project", root }, Assert.Single(bench.Starter.Arguments).ToArray());
                Assert.False(File.Exists(Path.Combine(root, "player-request.json")));
            }
            finally { w.Close(); }
        });
    }
}
#endif
