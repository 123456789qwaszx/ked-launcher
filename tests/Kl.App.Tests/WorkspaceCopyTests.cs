using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Kl.Core.Tests;

namespace Kl.App.Tests;

public sealed partial class ProjectWindowTests
{
    [Fact]

    public void WorkspaceCanSaveACopyWithoutOpeningAnEmbeddedTab()
    {
        using Bench bench = new();
        var session = bench.Open();
        session.Workspace = true;
        var root = FakeProject.Make(bench.Work, "draft", "모래 시장");
        FakeProject.AddStory(root, "day", staging: true, game: true);
        session.OpenProject(root);
        HeadlessUi.Run(() =>
        {
            var manager = new MainWindow(session, null, false, companion: true);
            manager.Show();
            try
            {
                manager.ProjectDetails.Click("작업 공간 열기");
                manager.WorkbenchHead.Click("내 작품으로 저장");
                var copy = Assert.IsType<Window>(manager.CopyDialog);
                var fields = copy.GetVisualDescendants().OfType<TextBox>().ToArray();
                fields.Single(b => b.Name == "CopyName").Text = "별빛 시장";
                fields.Single(b => b.Name == "CopyParent").Text = bench.Work;
                copy.UpdateLayout();
                copy.GetVisualDescendants().OfType<Button>().Single(b => Equals(b.Content, "저장하고 열기"))
                    .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                for (int i = 0; i < 100 && manager.CopyDialog != null; i++)
                    HeadlessUi.Pump(Task.Delay(20));
                Assert.Null(manager.CopyDialog);
                Assert.Equal("별빛 시장", session.Project()!.Project!.Name);
                Assert.True(Directory.Exists(root));
            }
            finally { manager.Close(); }
        });
    }
}
