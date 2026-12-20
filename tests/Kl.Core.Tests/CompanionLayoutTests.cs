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
}
