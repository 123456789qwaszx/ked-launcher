using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Kl.App.Tests;

public sealed partial class ProjectWindowTests
{
    [Fact]
    public void ToolbarGripCoversEdgeWithoutOverlappingButtons()
    {
        using Bench bench = new();
        HeadlessUi.Run(() =>
        {
            var bar = new CompanionWindow(bench.Open());
            bar.Show();
            try
            {
                foreach (bool vertical in new[] { false, true })
                {
                    if (vertical) bar.Flip();
                    Dispatcher.UIThread.RunJobs();
                    bar.UpdateLayout();
                    Avalonia.Headless.AvaloniaHeadlessPlatform.ForceRenderTimerTick(2);
                    Dispatcher.UIThread.RunJobs();
                    var grip = bar.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "MoveGrip");
                    var box = grip.Bounds;
                    Assert.True(box.Width >= 36 && box.Height >= 32);
                    Assert.Equal(vertical ? bar.Bounds.Width : bar.Bounds.Height, vertical ? box.Width : box.Height);
                    foreach (var point in new[] { new Point(2, 2), box.Center, new Point(box.Right - 2, box.Bottom - 2) })
                        Assert.Same(grip, bar.InputHitTest(point));
                    var game = bar.GetVisualDescendants().OfType<Button>().Single(b => Equals(b.Content, "게임 가져오기"));
                    Assert.NotSame(grip, bar.InputHitTest(game.TranslatePoint(new Point(4, 4), bar)!.Value));
                    RenderShots.Save(bar, vertical ? "vertical-grip" : "grip");
                }
            }
            finally { bar.Close(); }
        });
    }
}
