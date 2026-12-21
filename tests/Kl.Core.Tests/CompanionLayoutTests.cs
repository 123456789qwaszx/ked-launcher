using static Kl.Core.WindowPlan;

namespace Kl.Core.Tests;

public class CompanionLayoutTests
{
    [Theory]
    [InlineData(1280,720,1,true)]
    [InlineData(1280,720,1.25,false)]
    [InlineData(1280,720,1.5,false)]
    [InlineData(1440,900,1,true)]
    [InlineData(1440,900,1.25,false)]
    [InlineData(1440,900,1.5,false)]
    [InlineData(1920,1080,1.5,true)]
    public void SmallScreen(int w,int h,double scale,bool side)
    {
        WorkArea a = new(new(-w, 10, w, h), scale);
        Assert.Empty(Arrange(Game,a).Windows);
        Assert.True(Arrange(Write,a).SwitchOnly);
        var plan = Arrange(Stage,a);
        Assert.Equal(side,!plan.SwitchOnly);
        if (!side) { Assert.Empty(plan.Windows); return; }
        Assert.Equal(0,plan.Windows[Stage].Right);
        Assert.True(plan.Windows[Game].Width >= a.Px(800));
        Assert.Equal(a.Px(12),plan.Windows[Stage].X-plan.Windows[Game].Right);
        Assert.False(plan.Windows.ContainsKey(ToolsFile.AssetsRole));
    }
    [Fact]
    public void DualUsesClosestEdge()
    {
        WorkArea a = new(new(0,0,1920,1040),1);
        WorkArea b = new(new(-1800,-20,1800,980),1.5);
        Assert.Equal(new Frame(-690,-20,690,980),Arrange(Stage,a,b).Windows[Stage]);
        Assert.Equal(b.Area,Arrange(Write,a,b).Windows[Game]);
        Assert.Equal(a.Area,Arrange(Write,a,b).Windows[Write]);
        Assert.Equal(968,Arrange(Stage,new(new(0,0,1440,900),1)).Windows[Game].Width);
    }
    [Theory]
    [InlineData(Write, 1920, 1040, 1)]
    [InlineData(Write, 1920, 1040, 1.25)]
    [InlineData(Stage, 1920, 1040, 1)]
    [InlineData(Stage, 1440, 860, 1)]
    [InlineData(Write, 2560, 1400, 1.5)]
    [InlineData(Stage, 2160, 3840, 2)]
    public void VerticalWorkspaceFitsGameAboveEditorAndRoundTrips(string role, int width, int height, double scale)
    {
        WorkArea main = new(new(0, 0, 1920, 1040), 1);
        WorkArea active = new(new(-width, 18, width, height), scale);
        var plan = Stacked(role, active);
        Assert.False(plan.SwitchOnly);
        var game = plan.Windows[Game];
        var tool = plan.Windows[role];
        Assert.Equal(active.Area.Y, game.Y);
        Assert.Equal(active.Px(8), tool.Y - game.Bottom);
        Assert.Equal(active.Area.Bottom, tool.Bottom);
        Assert.Equal(active.Area.Width, tool.Width);
        Assert.True(tool.Height >= active.Px(Minimum(role).Height));
        Assert.InRange(game.X, active.Area.X, active.Area.Right - game.Width);
        Assert.InRange(Math.Abs(game.Width - game.Height * 16d / 9), 0, 1);
        foreach (var (key, frame) in plan.Windows)
            Assert.Equal(frame, RelativeFrame.Capture(frame, [main, active]).Resolve(key, [main, active]));
    }

    [Fact]
    public void VerticalWorkspaceRefusesToOverlapWhenScreenIsTooSmall()
    {
        var plan = Stacked(Write, new(new(0, 0, 1280, 720), 1));
        Assert.True(plan.SwitchOnly);
        Assert.Empty(plan.Windows);
    }

    [Theory]
    [InlineData(Stage, 1920, 1040, 1)]
    [InlineData(Stage, 1920, 1040, 1.5)]
    [InlineData(Stage, 1280, 720, 1.25)]
    [InlineData(Write, 2560, 1400, 1.5)]
    [InlineData(Game, 1920, 1040, 1.25)]
    [InlineData(ToolsFile.AssetsRole, 1440, 860, 1)]
    public void ResetCentersInsideWorkArea(string role, int w, int h, double scale)
    {
        var screen = new WorkArea(new(-w, 40, w, h), scale);
        var frame = ResetFrame(role, screen);
        Assert.InRange(frame.Width, screen.Px(Minimum(role).Width), w);
        Assert.InRange(frame.Height, screen.Px(Minimum(role).Height), h);
        Assert.Equal(-w + (w - frame.Width) / 2, frame.X);
        Assert.Equal(40 + (h - frame.Height) / 2, frame.Y);
        if (role == Stage) Assert.True(frame.Width > frame.Height);
        if (role == Game) Assert.InRange(Math.Abs(frame.Width - frame.Height * 16d / 9), 0, 1);
    }
}
