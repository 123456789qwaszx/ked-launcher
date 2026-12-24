#if K05_MODULES
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Kl.Core.Tests;

namespace Kl.App.Tests;

public sealed partial class ProjectWindowTests
{
    [Fact]
    public void 빈_상태에서_메뉴를_열고_견본이나_작품이_없어도_다시_시도할_수_있다()
    {
        using Bench bench = new();
        var session = bench.Open();
        HeadlessUi.Run(() =>
        {
            var window = new MainWindow(session, null, false);
            window.Show();
            try
            {
                Assert.Equal("프로젝트 선택", window.ProjectTitle);
                window.ProjectChoices();
                Assert.Equal(["새 프로젝트", "폴더 열기", "사본 저장", "프로젝트 목록"], window.ProjectActions.Buttons);
                Assert.False(window.ProjectActions.IsEnabled("사본 저장"));
                window.ProjectActions.Click("새 프로젝트");
                Assert.Equal(Screen.Projects, window.Screen);
                Assert.NotNull(window.DownloadedTemplates);
                Assert.Null(window.Templates);
                Assert.Empty(session.RecentProjects);
                window.NewProject(Path.Combine(bench.Work, "새 작품"));
                Assert.Equal("새 작품", window.ProjectTitle);
                window.ProjectChoices();
                Assert.True(window.ProjectActions.IsEnabled("사본 저장"));
                window.ProjectActions.Click("사본 저장");
                Assert.NotNull(window.CopyDialog);
                window.CopyDialog.Close();
                HeadlessUi.Pump(Task.Delay(30));
                Assert.Equal(Screen.Workbench, window.Screen);
                Assert.Single(session.RecentProjects);
            }
            finally { window.Close(); }
        });
    }

    [Fact]
    public void 최근_작품의_사라진_경로를_구별하고_탭을_바꿔도_선택한_작품이_유지된다()
    {
        using Bench bench = new();
        var session = bench.Open();
        string first = FakeProject.Make(bench.Work, "one", "첫 작품");
        string missing = FakeProject.Make(bench.Work, "two");
        session.OpenProject(first);
        session.OpenProject(missing);
        Directory.Move(missing, missing + "-moved");
        HeadlessUi.Run(() =>
        {
            var window = new MainWindow(session, null, false);
            window.Show();
            try
            {
                var menu = Assert.IsType<Flyout>(window.ProjectToggle.Flyout);
                menu.ShowAt(window.ProjectToggle);
                HeadlessUi.Pump(Task.Delay(30));
                var items = Assert.IsAssignableFrom<Control>(menu.Content).GetVisualDescendants().OfType<Button>()
                    .Where(b => AutomationProperties.GetName(b)?.StartsWith("최근 작품 · ") == true).ToArray();
                Assert.Equal(2, items.Length);
                Assert.Single(items, b => !b.IsEnabled);
                Assert.Single(items, b => b.IsEnabled).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.Equal("첫 작품", window.ProjectTitle);
                window.Nav.Click("스토리");
                Assert.Null(window.ActiveView);
                window.Nav.Click("설정");
                window.SettingsHead.Click("도구 관리…");
                Assert.Equal(first, session.Project()!.Project!.Folder);
                Assert.Equal("첫 작품", window.ProjectTitle);
                window.ProjectChoices();
                window.ProjectActions.Click("프로젝트 목록");
                Assert.Equal(Screen.Projects, window.Screen);
                Assert.Equal(first, session.RecentProjects.First());
            }
            finally { window.Close(); }
        });
    }
}
#endif
