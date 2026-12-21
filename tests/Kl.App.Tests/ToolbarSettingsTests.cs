using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Kl.App.Tests;

public sealed partial class ProjectWindowTests
{
    [Fact]
    public void ToolbarMoreShowsQuickActionsAndKeepsStartupInSettings()
    {
        using Bench bench = new();
        HeadlessUi.Run(() =>
        {
            var bar = new CompanionWindow(bench.Open());
            bar.Show();
            try
            {
                ClickBar(bar, "•••");
                var options = bar.MoreMenu.Items.OfType<MenuItem>().ToArray();
                Assert.Equal(new[] { "세로로 전환", "항상 위에 고정", "설정…", "단축키…", "게임과 도구 함께 종료…" },
                    options.Select(i => i.Header?.ToString()));
                options[1].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                bar.MoreMenu.Close();
                bar.Flip();
                ClickBar(bar, "•••");
                Assert.Equal("가로로 전환", options[0].Header);
                Assert.True(options[1].IsChecked);
                bar.MoreMenu.Close();
                Assert.Empty(bench.Starter.Started);
            }
            finally { bar.Close(); }
        });
    }

    [Theory]
    [InlineData("game", 1, "manage")]
    [InlineData("manage", 2, "classic")]
    [InlineData("classic", 0, "game")]
    public void ToolbarStartupChangesOnlyOnSave(string initial, int choice, string expected)
    {
        using Bench bench = new();
        var file = Path.Combine(bench.Work, "startup");
        File.WriteAllText(file, initial);
        HeadlessUi.Run(() =>
        {
            var bar = new CompanionWindow(bench.Open());
            bar.Show();
            try
            {
                foreach (var action in new[] { "취소", "저장" })
                {
                    var dialog = bar.BuildToolbarSettings(file);
                    dialog.Show(bar);
                    Dispatcher.UIThread.RunJobs();
                    dialog.UpdateLayout();
                    var radios = dialog.GetVisualDescendants().OfType<RadioButton>().ToArray();
                    Assert.Equal(3, radios.Length);
                    Assert.Single(radios, r => r.IsChecked == true);
                    radios[choice].IsChecked = true;
                    if (choice == 0) RenderShots.Save(dialog, "settings");
                    dialog.GetVisualDescendants().OfType<Button>().Single(b => Equals(b.Content, action))
                        .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Assert.False(dialog.IsVisible);
                    Assert.Equal(action == "취소" ? initial : expected, WorkspaceStart.ReadMode(file));
                }
                Assert.Empty(bench.Starter.Started);
            }
            finally { bar.Close(); }
        });
    }
}
