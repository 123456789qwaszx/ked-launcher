using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Kl.App.Tests;

public sealed partial class ProjectWindowTests
{
    private static void ClickBar(CompanionWindow bar, string title)
    {
        var button = bar.GetVisualDescendants().OfType<Button>().Single(b => Equals(b.Content, title));
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
    }

    private static void PickItem(CompanionWindow bar, string title)
    {
        Assert.True(bar.ProjectMenu.IsOpen);
        var item = bar.ProjectMenu.Items.OfType<MenuItem>().Single(i => Equals(i.Header, title));
        item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        bar.ProjectMenu.Close();
        Dispatcher.UIThread.RunJobs();
    }

    [Fact]
    public void CompanionCanReopenPickerAfterManagerCloseAndRestoreMinimizedManager()
    {
        using Bench bench = new();
        var session = bench.Open();
        HeadlessUi.Run(() =>
        {
            var bar = new CompanionWindow(session);
            bar.Show();
            try
            {
                Assert.False(bar.ProjectMenu.IsOpen);
                ClickBar(bar, "작품 선택 ˅");
                Assert.Null(bar.Manager);
                PickItem(bar, "전체 목록 · 새 프로젝트");
                var first = Assert.IsType<MainWindow>(bar.Manager);
                Assert.Equal(Screen.Projects, first.Screen);
                first.Close();
                Assert.Null(bar.Manager);
                ClickBar(bar, "작품 선택 ˅");
                PickItem(bar, "Player 설치 · 도구 관리");
                var second = Assert.IsType<MainWindow>(bar.Manager);
                Assert.NotSame(first, second);
                Assert.Equal(Screen.Tools, second.Screen);
                second.WindowState = WindowState.Minimized;
                ClickBar(bar, "관리");
                Assert.Same(second, bar.Manager);
                Assert.Equal(WindowState.Normal, second.WindowState);
                second.Hide();
                ClickBar(bar, "관리");
                Assert.True(second.IsVisible);
                second.Close();
                ClickBar(bar, "관리");
                Assert.True(bar.Manager!.IsVisible);
                Assert.Empty(bench.Starter.Started);
            }
            finally { bar.Close(); }
        });
    }

    [Fact]
    public void CompanionMissingPlayerShowsReasonAndAllowsRetry()
    {
        using Bench bench = new();
        var session = bench.Open();
        HeadlessUi.Run(() =>
        {
            var bar = new CompanionWindow(session);
            bar.Show();
            try
            {
                ClickBar(bar, "게임 열기");
                PickItem(bar, "견본 게임 실행");
                Assert.Contains(bar.GetVisualDescendants().OfType<TextBlock>(),
                    t => t.IsVisible && t.Text?.Contains("Player를 먼저 설치") == true);
                ClickBar(bar, "게임 열기");
                Assert.True(bar.ProjectMenu.IsOpen);
                bar.ProjectMenu.Close();
                Assert.Null(session.Project());
                Assert.Empty(bench.Starter.Started);
            }
            finally { bar.Close(); }
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CompanionLaunchesSampleOnlyForExplicitPlay(bool play)
    {
        using Bench bench = new();
        var session = bench.Open();
        await bench.InstallAsync(session, Player, "Player");
        Bundle(bench, "0.1.0", "day");
        HeadlessUi.Run(() =>
        {
            var bar = new CompanionWindow(session);
            bar.Show();
            try
            {
                ClickBar(bar, "게임 열기");
                Assert.True(bar.ProjectMenu.IsOpen);
                bar.ProjectMenu.Close();
                Assert.Empty(bench.Starter.Started);
                ClickBar(bar, play ? "게임 열기" : "작품 선택 ˅");
                PickItem(bar, play ? "견본 게임 실행" : "견본 열기");
                Assert.Null(bar.Manager);
                Assert.Equal(bench.Paths.SampleProject, session.Project()!.Project!.Folder);
                if (!play)
                {
                    Assert.Empty(bench.Starter.Started);
                    ClickBar(bar, "견본 작품 ˅");
                    PickItem(bar, "견본 작품");
                    Assert.Empty(bench.Starter.Started);
                    ClickBar(bar, "게임 열기");
                }
                Assert.Equal(["--project", bench.Paths.SampleProject], Assert.Single(bench.Starter.Arguments));
            }
            finally { bar.Close(); }
        });
    }
}
