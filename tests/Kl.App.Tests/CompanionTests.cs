using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Kl.Core.Tests;

namespace Kl.App.Tests;

public sealed partial class ProjectWindowTests
{
    [Fact]
    public void CompanionFoldsAndReturnsWithoutStartingEditors()
    {
        using Bench bench = new();
        var session = bench.Open();
        var root = FakeProject.Make(bench.Work, "draft", "모래 시장");
        FakeProject.AddStory(root, "day", game: true);
        session.OpenProject(root);
        HeadlessUi.Run(() =>
        {
            var bar = new CompanionWindow(session);
            bar.Show();
            try
            {
                Dispatcher.UIThread.RunJobs();
                bar.UpdateLayout();
                Assert.True(bar.Bounds.Height < 150);
                RenderShots.Save(bar, "toolbar");
                var fold = bar.GetVisualDescendants().OfType<Button>().Single(b => Equals(b.Content, "접기"));
                fold.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.Contains("펼치기", fold.Content?.ToString());
                bar.ReturnToGame();
                Assert.Equal("접기", fold.Content);
                Assert.Empty(bench.Starter.Started);
            }
            finally { bar.Close(); }
        });
    }
}
