namespace Kl.Core.Tests;

public sealed partial class ProjectSessionTests
{
    [Theory]
    [InlineData("empty", false, false)]
    [InlineData("dialogue", true, false)]
    [InlineData("classic", true, true)]
    [InlineData("cycle", true, false)]
    public void L08SingleStoryRoundTrip(string fixture, bool hasScript, bool hasStaging)
    {
        using Bench bench = new();
        var session = bench.Open();
        string root = Path.Combine(AppContext.BaseDirectory, "l08", fixture);
        var original = KedProject.Read(root).Project!;
        var result = session.SaveProjectCopy(original, bench.Work, "내 작품");
        Assert.Null(result.Problem);
        var copy = session.OpenProject(result.Project!.Folder).Project!;
        Assert.NotEqual(original.ProjectId, copy.ProjectId);
        Assert.Equal(original.Template, copy.Template);
        Assert.Equal(original.Manifest, KedProject.Read(root).Project!.Manifest);
        Assert.Equal(hasScript, copy.Story?.HasGame == true);
        Assert.Equal(hasStaging, copy.Story?.HasStaging == true);
        Assert.Equal(hasScript, KedProject.ManuscriptProblem(copy) != null);
        Assert.False(Directory.Exists(Path.Combine(copy.Folder, "stories")));
        Assert.False(File.Exists(Path.Combine(copy.Folder, "ked-player.json")));
        if (!hasScript)
        {
            Assert.Null(copy.Story);
            Assert.False(Directory.Exists(Path.Combine(copy.Folder, "story")));
            return;
        }
        Assert.Equal(Path.Combine(copy.Folder, "story", "project.vnproject.json"), copy.Story!.Manuscript);
        foreach (var file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(root, file);
            if (relative == KedProject.FileName) continue;
            Assert.Equal(File.ReadAllBytes(file), File.ReadAllBytes(Path.Combine(copy.Folder, relative)));
        }
        Assert.NotNull(session.SelectedPlayer(copy).Problem);
        Assert.Equal(copy.Template.Id, Assert.Single(session.ProjectRows()).Binding!.TemplateId);
        Assert.Equal(copy.Story.Manuscript, session.Workbench()!.Current!.Manuscript);
        Assert.False(session.CreateManuscript(copy).Ok);
    }
}
