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
        Assert.Equal(GameState.Starting, session.EnterGame(true).State);
        Assert.Equal(GameState.Starting, session.EnterGame().State);
        using var file = File.Open(Path.Combine(project.Folder, PlayerLink.LockFileName), FileMode.Create, FileAccess.Write, FileShare.None);
        Assert.Equal(GameState.Running, session.EnterGame().State);
        Assert.Equal(GameState.Unknown, bench.Open().EnterGame(true).State);
        Assert.Equal(["--project", project.Folder], Assert.Single(bench.Starter.Arguments));
        Assert.False(File.Exists(Path.Combine(project.Folder, PlayerLink.RequestFileName)));
    }

    [Fact]
    public void CompanionDoesNotGuessMissingOrAmbiguousProjects()
    {
        using Bench bench = new();
        var session = bench.Open();
        Assert.Equal(GameState.Closed, session.EnterGame(true).State);
        var root = FakeProject.Make(bench.Work);
        FakeProject.AddStory(root, "a", game: true);
        FakeProject.AddStory(root, "b", game: true);
        session.OpenProject(root);
        Assert.Contains("선택", session.EnterGame().Note);
        session.SelectStory(root, "a");
        Assert.Equal(GameState.Closed, session.EnterGame().State);
        Directory.Move(root, root + "-away");
        Assert.Equal(GameState.Closed, session.EnterGame(true).State);
        Assert.Empty(bench.Starter.Started);
    }
}
