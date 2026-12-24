using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Kl.Core.Tests;

namespace Kl.App.Tests;

public sealed partial class ProjectWindowTests
{
    [Fact]
    public void ToolbarCloseIconHasAccessibleNameAndClosesIdleBar()
    {
        using Bench bench = new();
        HeadlessUi.Run(() =>
        {
            var bar = new CompanionWindow(bench.Open());
            bar.Show();
            var close = bar.GetVisualDescendants().OfType<Button>().Single(b => Equals(b.Content, "×"));
            Assert.Equal("도구 모음 닫기", Avalonia.Automation.AutomationProperties.GetName(close));
            Assert.Equal("도구 모음 닫기", ToolTip.GetTip(close));
            ClickBar(bar, "×");
            Assert.False(bar.IsVisible);
        });
    }

    [Fact]
    public void CompanionRestoresInsideRemainingWorkArea()
    {
        var work = new Avalonia.PixelRect(-1440, 40, 1440, 860);
        Assert.Equal(new Avalonia.PixelPoint(-480, 40), CompanionWindow.Fit(work, new(480, 80), new(300, -50), false));
        Assert.Equal(new Avalonia.PixelPoint(-960, 56), CompanionWindow.Fit(work, new(480, 80), default, true));
    }

    [Fact]
    public void CompanionStaysExpandedWithoutStartingEditors()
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
                bar.Flip();
                Dispatcher.UIThread.RunJobs();
                bar.UpdateLayout();
                RenderShots.Save(bar, "vertical");
                bar.Flip();
                bar.ReturnToGame();
                Assert.DoesNotContain(bar.GetVisualDescendants().OfType<Button>(), b => b.Content is "접기" or "펼치기");
                Assert.Empty(bench.Starter.Started);
            }
            finally { bar.Close(); }
        });
    }

    [Fact]
    public async Task ClosingToolbarKeepsDirectorSaveConnectionUntilWriterExits()
    {
        using Bench bench = new();
        var session = bench.Open();
        var root = FakeProject.Make(bench.Work);
        FakeProject.AddStory(root, "day", staging: true, game: true);
        session.OpenProject(root);
        await bench.InstallAsync(session, Writer, "Story Director");
        HeadlessUi.Run(() =>
        {
            var bar = new CompanionWindow(session);
            bar.Show();
            try
            {
                Assert.False(bar.GetVisualDescendants().OfType<Button>().Single(b => Equals(b.Content, "이 대사 고치기")).IsEnabled);
                Assert.True(session.OpenTool(Kl.Core.ToolsFile.WriterRole).Ok);
                ClickBar(bar, "×");
                Assert.True(bar.IsVisible);
                Assert.NotNull(session.OwnedEditor(Kl.Core.ToolsFile.WriterRole));
                Assert.Contains(bar.GetVisualDescendants().OfType<TextBlock>(), t => t.IsVisible && t.Text?.Contains("연결 유지") == true);
                bar.ReturnToGame();
                Assert.Single(bench.Starter.Started);
            }
            finally { bench.Starter.ExitsAtOnce = true; bar.Close(); }
            Assert.False(bar.IsVisible);
        });
    }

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
