using Avalonia.Controls;
using Avalonia.Input;
using Kl.Core.Tests;
using Kl.Core;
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

    private static void CheckTemplate(CompanionWindow bar, string name, Avalonia.Media.IBrush color, string? command = null, string managerLabel = "게임 구성")
    {
        var label = Assert.Single(bar.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == name);
        var strip = Assert.IsType<StackPanel>(label.Parent);
        Assert.Same(color, Assert.IsType<Avalonia.Controls.Shapes.Ellipse>(strip.Children[0]).Fill);
        var commands = Assert.IsType<StackPanel>(strip.Parent);
        Assert.Equal(managerLabel, Assert.IsType<Button>(commands.Children[0]).Content);
        Assert.Same(strip, commands.Children[1]);
        var button = Assert.IsType<Button>(commands.Children[2]);
        if (command == null) Assert.True(button.Content is "게임 열기" or "게임으로");
        else Assert.Equal(command, button.Content);
        Assert.Contains(name, ToolTip.GetTip(strip)?.ToString());
        Assert.Null(strip.ContextMenu);
        Assert.DoesNotContain(bar.GetVisualDescendants().OfType<Button>(), b =>
            b.Content is "관리" or "작품 선택 ˅" or "견본 작품 ˅" or "작품 폴더 열기…");
    }

    [Fact]
    public void CompanionConfigurationRestoresManagerAndPreservesShortcut()
    {
        using Bench bench = new();
        HeadlessUi.Run(() =>
        {
            var bar = new CompanionWindow(bench.Open());
            bar.Show();
            try
            {
                CheckTemplate(bar, "프로젝트", Look.Soft, "새 프로젝트");
                RenderShots.Save(bar, "empty");
                Assert.Null(bar.Manager);
                ClickBar(bar, "새 프로젝트");
                var first = Assert.IsType<MainWindow>(bar.Manager);
                Assert.Equal(Screen.Projects, first.Screen);
                Assert.NotNull(first.DownloadedTemplates);
                Assert.Null(first.Templates);
                first.Close();
                Assert.Null(bar.Manager);
                Assert.True(bar.InvokeShortcut(Key.D6, KeyModifiers.Control | KeyModifiers.Shift));
                var second = Assert.IsType<MainWindow>(bar.Manager);
                Assert.NotSame(first, second);
                second.WindowState = WindowState.Minimized;
                ClickBar(bar, "게임 구성");
                Assert.Same(second, bar.Manager);
                Assert.Equal(WindowState.Normal, second.WindowState);
                second.Hide();
                ClickBar(bar, "게임 구성");
                Assert.True(second.IsVisible);
                second.Close();
                Assert.Empty(bench.Starter.Started);
            }
            finally { bar.Close(); }
        });
    }

    [Fact]
    public async Task CompanionSampleIsChosenInLauncherAndRunsOnlyOnExplicitPlay()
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
                ClickBar(bar, "게임 구성");
                var manager = Assert.IsType<MainWindow>(bar.Manager);
                Assert.Contains("새 프로젝트", manager.ProjectsHead.Buttons);
                manager.OpenProjectFolder(session.OpenSample().Project!.Folder);
                Assert.Equal(bench.Paths.SampleProject, session.Project()!.Project!.Folder);
                manager.Close();
                Dispatcher.UIThread.RunJobs();
                Assert.Empty(bench.Starter.Started);
                CheckTemplate(bar, "정통 비주얼 노벨", Look.Ok);
                RenderShots.Save(bar, "ready");
                bar.Flip();
                CheckTemplate(bar, "정통 비주얼 노벨", Look.Ok);
                RenderShots.Save(bar, "vertical-ready");
                bar.Flip();
                ClickBar(bar, "게임 열기");
                Assert.Equal(["--project", bench.Paths.SampleProject], Assert.Single(bench.Starter.Arguments));
                CheckTemplate(bar, "정통 비주얼 노벨", Look.Ok);
            }
            finally { bar.Close(); }
        });
    }

    [Fact]
    public void CompanionRechecksSameProjectAfterTemplateOrRequiredFileChanges()
    {
        using Bench bench = new();
        var session = bench.Open();
        string root = FakeProject.Make(bench.Work);
        FakeProject.AddStory(root, "day", game: true);
        var project = session.OpenProject(root).Project!;
        var exe = Path.Combine(bench.Work, "External.exe");
        File.WriteAllText(exe, "external");
        var item = session.RegisterPlayer("my-template", "1.0.0", "0.6", exe).Item!;
        Assert.Null(session.ApplyContent(root, item).Problem);
        HeadlessUi.Run(() =>
        {
            var bar = new CompanionWindow(session);
            bar.Show();
            try
            {
                CheckTemplate(bar, "템플릿 미선택", Look.Blocked);
                ClickBar(bar, "게임 구성");
                Assert.Null(session.SelectPlayer(project, session.SelectedPlayer(project), item.Player));
                bar.Manager!.Close();
                CheckTemplate(bar, "my-template", Look.Ok);
                File.WriteAllText(Path.Combine(bench.Work, "ked-runtime-files.json"), """["panel.png"]""");
                ClickBar(bar, "게임 열기");
                CheckTemplate(bar, "my-template", Look.Blocked);
                Assert.Empty(bench.Starter.Started);
                RenderShots.Save(bar, "broken");
                var png = Path.Combine(bench.Work, "panel.png");
                File.WriteAllBytes(png, new byte[64]);
                ClickBar(bar, "게임 열기");
                CheckTemplate(bar, "my-template", Look.Blocked);
                Assert.Contains(bar.GetVisualDescendants().OfType<TextBlock>(), t => t.Text?.Contains("PNG") == true);
                Assert.Empty(bench.Starter.Started);
                File.WriteAllBytes(png, Convert.FromBase64String(
                    "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII="));
                ClickBar(bar, "게임 구성");
                bar.Manager!.Close();
                CheckTemplate(bar, "my-template", Look.Ok);
            }
            finally { bar.Close(); }
        });
    }
}
