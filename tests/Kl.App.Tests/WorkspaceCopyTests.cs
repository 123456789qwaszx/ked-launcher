using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Kl.Core.Tests;

namespace Kl.App.Tests;

public sealed partial class ProjectWindowTests
{
    [Fact]
    public void SelectionRejectsStaleCommandsAndProtectsExistingGameData()
    {
        using Bench bench = new();
        var session = bench.Open();
        var first = FakeProject.Make(bench.Work, "one", "첫 작품");
        var second = FakeProject.Make(bench.Work, "two", "두 번째");
        FakeProject.AddStory(first, "day");
        FakeProject.AddStory(second, "other", manuscript: false, game: true);
        session.OpenProject(second);
        session.OpenProject(first);
        HeadlessUi.Run(() =>
        {
            var manager = new MainWindow(session, null, false);
            manager.Show();
            try
            {
                var previous = manager.ProjectDetails;
                Assert.Equal(first, previous.Tool);
                Assert.True(manager.OnKey(Key.Down, KeyModifiers.None));
                Assert.Equal(second, manager.ProjectDetails.Tool);
                previous.Click("프로젝트 리소스");
                Assert.Equal(Screen.Projects, manager.Screen);
                Assert.Null(manager.CopyDialog);
                Assert.Equal(first, session.Project()!.Project!.Folder);
                Assert.DoesNotContain("원고 만들기", manager.ProjectDetails.Buttons);
                Assert.Contains(manager.ProjectDetails.Lines, line => line.Contains("복구"));
                Assert.True(manager.ProjectDetails.IsEnabled("검사 및 배포…"));
                Assert.Empty(bench.Starter.Started);
            }
            finally { manager.Close(); }
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WorkspaceCanSaveACopyWithoutOpeningAnEmbeddedTab(bool running)
    {
        using Bench bench = new();
        var session = bench.Open();
        var root = FakeProject.Make(bench.Work, "draft", "모래 시장");
        FakeProject.AddStory(root, "day", staging: true, game: true);
        var original = session.OpenProject(root).Project!;
        if (running) session.ReportWorkbench(new("session", original.ProjectId, "hash", root, true, "Running", false, false, false));
        HeadlessUi.Run(() =>
        {
            var manager = new MainWindow(session, null, false);
            manager.Show();
            try
            {
                Assert.DoesNotContain("내 작품으로 저장", manager.ProjectDetails.Buttons);
                Assert.Single(manager.ProjectRows).Click("프로젝트 복제…");
                var copy = Assert.IsType<Window>(manager.CopyDialog);
                var fields = copy.GetVisualDescendants().OfType<TextBox>().ToArray();
                fields.Single(b => b.Name == "CopyName").Text = "별빛 시장";
                fields.Single(b => b.Name == "CopyParent").Text = bench.Work;
                copy.UpdateLayout();
                copy.GetVisualDescendants().OfType<Button>().Single(b => Equals(b.Content, "사본 저장"))
                    .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                for (int i = 0; i < 100 && manager.CopyDialog != null; i++)
                    HeadlessUi.Pump(Task.Delay(20));
                Assert.Null(manager.CopyDialog);
                var saved = Path.Combine(bench.Work, "별빛 시장");
                Assert.Equal(running ? root : saved, session.Project()!.Project!.Folder);
                Assert.NotEqual(original.ProjectId, session.ReadEditableProject(saved).Project!.ProjectId);
                Assert.Equal(Screen.Projects, manager.Screen);
                Assert.Contains(manager.ProjectRows, row => row.Tool == saved);
                Assert.Equal(running ? root : saved, manager.ProjectDetails.Tool);
                Assert.Equal(running ? root : null, session.WorkspaceFolder);
                Assert.Empty(bench.Starter.Started);
                Assert.True(Directory.Exists(root));
            }
            finally { manager.Close(); }
        });
    }
}
