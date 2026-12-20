namespace Kl.Core.Tests;

public class LayoutBookTests
{
    [Fact]
    public void UnplugDoesNotMutateTheStoredLayout()
    {
        WorkArea a = new(new(0,0,1600,1000),1), b = new(new(-1920,40,1920,1080),1.5);
        Frame original = new(-900,60,850,950);
        var stored = RelativeFrame.Capture(original,[a,b]);
        Assert.Equal(1,stored.Screen);
        var rescued = stored.Resolve(WindowPlan.Stage,[a]);
        Assert.InRange(rescued.X,0,a.Area.Width-rescued.Width);
        Assert.InRange(rescued.Y,0,a.Area.Height-rescued.Height);
        Assert.Equal(original,stored.Resolve(WindowPlan.Stage,[a,b]));
    }

    [Fact]
    public void NamesAndProjectChoiceSurviveRestartWithoutPaths()
    {
        var path = Path.GetTempFileName();
        try
        {
            var b = new LayoutBook();
            var key = LayoutBook.Project("private-project");
            RelativeFrame frame = new(0,0,0,1,1);
            b.Presets["내 배치"] = new(new(){[WindowPlan.Game]=frame},WindowPlan.Game,"Off",false,true,frame);
            Assert.Empty(b.Startup);
            b.Startup[key]="내 배치";
            b.Save(path);
            b = LayoutBook.Load(path);
            b.Rename("내 배치","수정");
            b.Presets["수정"] = b.Presets["수정"] with { Vertical = true };
            b.Save(path);
            b = LayoutBook.Load(path);
            Assert.True(b.Presets[b.Startup[key]].Vertical);
            Assert.False(b.Startup.ContainsKey(LayoutBook.Project("copy")));
            Assert.DoesNotContain("private-project",File.ReadAllText(path));
            b.Rename("수정",null);
            Assert.Empty(b.Startup);
            Assert.Empty(b.Presets);
        }
        finally { File.Delete(path); }
    }
}
