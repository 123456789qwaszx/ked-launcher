namespace Kl.Core.Tests;

public sealed partial class ProjectSessionTests
{
    [Fact]
    public async Task CompanionStartsOnlyOneTitleAndNeverRestartsOnLock()
    {
        using Bench bench = new();
        var session = bench.Open();
        var project = Game(bench, session);
        await bench.InstallAsync(session, Player, "0.6.0");
        Assert.Equal(GameState.Starting, session.EnterGame().State);
        Assert.Equal(GameState.Starting, session.EnterGame().State);
        using var file = File.Open(Path.Combine(project.Folder, PlayerLink.LockFileName), FileMode.Create, FileAccess.Write, FileShare.None);
        Assert.Equal(GameState.Running, session.EnterGame().State);
        Assert.Equal(GameState.Unknown, bench.Open().EnterGame().State);
        Assert.Equal(["--project", project.Folder], Assert.Single(bench.Starter.Arguments));
        Assert.False(File.Exists(Path.Combine(project.Folder, PlayerLink.RequestFileName)));
    }

    [Fact]
    public void CompanionDoesNotGuessMissingOrAmbiguousProjects()
    {
        using Bench bench = new();
        var session = bench.Open();
        Assert.Equal(StartAction.NewProject, session.BeginStartup(manage: false).Action);
        var root = FakeProject.Make(bench.Work);
        FakeProject.AddStory(root, "a", game: true);
        FakeProject.AddStory(root, "b", game: true);
        session.OpenProject(root);
        Assert.Contains("선택", session.EnterGame().Note);
        session.SelectStory(root, "a");
        Assert.Equal(GameState.Closed, session.EnterGame().State);
        Directory.Move(root, root + "-away");
        Assert.Equal(StartAction.FindProject, session.BeginStartup(manage: false).Action);
        Assert.Empty(bench.Starter.Started);
    }

    [Fact]
    public async Task CompanionKeepsOneOwnedProcessPerRole()
    {
        using Bench bench = new(assets: true);
        var session = bench.Open();
        session.Workspace = true;
        string root = FakeProject.Make(bench.Work);
        string story = FakeProject.AddStory(root, "day", staging: true, game: true);
        session.OpenProject(root);
        Assert.False(session.OpenTool(ToolsFile.StagerRole).Ok);
        foreach (var tool in new[] { Writer, Stager, "ked-fake-assets" }) await bench.InstallAsync(session, tool);
        var work = session.Workbench()!;
        foreach (var tool in work.Tools.Where(t => t.Role != ToolsFile.RiggerRole))
        {
            Assert.True(session.OpenTool(tool.Role, expected: work).Ok);
            Assert.NotNull(session.OwnedEditor(tool.Role));
            Assert.False(session.OpenTool(tool.Role, expected: work).Ok);
        }
        Assert.Equal(3, bench.Starter.Started.Count);
        Assert.Contains(bench.Starter.Arguments, a => a.SequenceEqual([root]));
        Assert.Contains(bench.Starter.Arguments, a => a.SequenceEqual([story]));
        Assert.Contains(bench.Starter.Arguments, a => a.SequenceEqual([work.Current!.Manuscript!]));
        string next = FakeProject.Make(bench.Work, "next");
        Assert.NotNull(session.OpenProject(next).Problem);
        Assert.Equal(root, session.Project()!.Project!.Folder);
        Assert.NotNull(session.OwnedEditor(ToolsFile.AssetsRole));
        Assert.False(session.OpenTool(ToolsFile.AssetsRole).Ok);
        Assert.Equal(3, bench.Starter.Started.Count);
        bench.Starter.ExitsAtOnce = true;
        Assert.NotNull(session.OpenProject(next).Project);
        Assert.Null(session.OwnedEditor(ToolsFile.AssetsRole));
    }
}
