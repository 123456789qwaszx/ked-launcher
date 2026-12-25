namespace Kl.Core.Tests;

public sealed partial class ProjectSessionTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RefuseUnstableCopyAndExport(bool active)
    {
        using Bench bench = new();
        var session = bench.Open();
        var root = FakeProject.Make(bench.Work,"current");
        FakeProject.AddStory(root,"day",game:true);
        var project = session.OpenProject(root).Project!;
        if (active) session.ReportWorkbench(new("id",project.ProjectId,"hash",root,false,"Closed",true,true,false));
        else File.WriteAllText(Path.Combine(Directory.CreateDirectory(Path.Combine(root,".ked","test")).FullName,"pending.json"),"[]");
        Assert.Contains("저장",session.SaveProjectCopy(project,bench.Work,"copy").Problem);
        Assert.False(Directory.Exists(Path.Combine(bench.Work,"copy")));
        Assert.Contains("저장",session.ReviewDistribution(root,"day").Problem);
        Assert.Throws<InvalidDataException>(() => session.RequireStableProject(root));
    }
}
