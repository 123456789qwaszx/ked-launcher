#if K05_MODULES
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Kl.Core.Tests;

namespace Kl.App.Tests;

public sealed partial class ProjectWindowTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task 새_작품은_취소할_수_있고_체크할_때만_첫_장면을_연다(bool play)
    {
        using Bench bench = new();
        var session = bench.Open();
        await bench.InstallAsync(session, Player, "Player", "0.6.0");
        StarterFixture.Prepare(bench.Paths, Player);
        HeadlessUi.Run(() =>
        {
            var window = new MainWindow(session, null, false);
            window.Show();
            try
            {
                Window Open()
                {
                    window.ProjectChoices();
                    window.ProjectActions.Click("새 작품");
                    return window.StarterDialog!;
                }
                Open().Close();
                HeadlessUi.Pump(Task.Delay(30));
                Assert.Empty(session.RecentProjects);
                var dialog = Open();
                var controls = dialog.GetVisualDescendants().ToArray();
                controls.OfType<TextBox>().Single(b => b.Name == "StarterName").Text = "우리의 첫 작품";
                controls.OfType<TextBox>().Single(b => b.Name == "StarterParent").Text = bench.Work;
                controls.OfType<CheckBox>().Single().IsChecked = play;
                controls.OfType<Button>().Single(b => b.Content as string == "만들기").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                for (int i = 0; i < 100 && window.StarterDialog != null; i++) HeadlessUi.Pump(Task.Delay(30));
                Assert.Null(window.StarterDialog);
                Assert.Equal("우리의 첫 작품", window.ProjectTitle);
                Assert.Equal(Path.Combine(bench.Work, "우리의 첫 작품", "story"), session.Workbench()!.Current!.Folder);
                if (play) Assert.Equal(new[] { "--project", Path.Combine(bench.Work, "우리의 첫 작품"), "--ked-launch", "previewStart" },
                    Assert.Single(bench.Starter.Arguments).ToArray());
                else Assert.Empty(bench.Starter.Arguments);
            }
            finally { window.StarterDialog?.Close(); window.Close(); }
        });
    }
}
#endif
