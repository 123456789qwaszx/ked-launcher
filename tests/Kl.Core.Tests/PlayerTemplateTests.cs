using System.IO.Compression;

namespace Kl.Core.Tests;

public sealed class PlayerTemplateTests : IDisposable
{
    private readonly TempFolder temp = new();
    private readonly FakeStarter starter = new() { ExitsAtOnce = true };
    private readonly LauncherPaths paths;
    private readonly LauncherSession session;
    private readonly string exe;
    private readonly ProjectView project;
    private readonly LibraryItem item;

    private LauncherSession Restart() => new(paths, new ToolsFile("owner", [Fake.Tool]),
        new FolderReleaseSource(temp.Root), starter, new(0, 5, 0), locations: new(temp.Sub("locations")));

    public PlayerTemplateTests()
    {
        paths = new(temp.Sub("launcher"));
        session = Restart();
        exe = Path.Combine(temp.Sub("build one"), "Full Player.exe");
        File.WriteAllText(exe, "one");
        var root = FakeProject.Make(temp.Root, "두 번째 밤", player: "0.6");
        string story = FakeProject.AddStory(root, "시장", game: true);
        File.WriteAllText(Path.Combine(story, "시장.vnproject.json"), """{"files":[]}""");
        project = session.OpenProject(root).Project!;
        item = session.RegisterPlayer("new-player", "1.2.0", "0.6", exe).Item!;
    }

    public void Dispose() => temp.Dispose();

    private void Choose()
    {
        Assert.Null(session.ApplyContent(project.Folder, item).Problem);
        var option = Assert.Single(session.ProjectPlayers(project).Items);
        Assert.Null(option.Problem);
        Assert.Null(session.SelectPlayer(project, session.SelectedPlayer(project), option.Template));
    }

    [Fact]
    public void OpensThePinnedPlayerAfterRestartWithoutAffectingOtherProjects()
    {
        var other = FakeProject.Make(temp.Root, "other");
        FakeProject.AddStory(other, "시장", game: true);
        string fallback = Path.Combine(temp.Root, "default.exe");
        File.WriteAllText(fallback, "default");
        new ProgramLocations(temp.Sub("locations")).Write("player", fallback);
        Choose();
        var reopened = Restart();
        Assert.Equal(PlayOutcome.Started, reopened.Play("시장").Outcome);
        Assert.Equal((exe, Path.GetDirectoryName(exe)), Assert.Single(starter.Started));
        Assert.Equal(["--project", project.Folder, "--story", "시장"], Assert.Single(starter.Arguments));
        Assert.DoesNotContain(temp.Root, File.ReadAllText(Path.Combine(project.Folder, "ked-player.json")));
        reopened.OpenProject(other);
        Assert.True(reopened.Play("시장").Ok);
        Assert.Equal(fallback, starter.Started.Last().File);
        reopened.OpenProject(project.Folder);
        File.AppendAllText(exe, "changed");
        Assert.False(reopened.Play("시장").Ok);
        File.Delete(exe);
        Assert.False(reopened.Play("시장").Ok);
        Assert.Equal(2, starter.Started.Count);
        Assert.Null(reopened.SelectPlayer(project, reopened.SelectedPlayer(project), null));
        Assert.True(reopened.Play("시장").Ok);
        Assert.Equal(fallback, starter.Started.Last().File);
    }

    [Fact]
    public void OfferContainsOnlyTheContractAndAssemblyRequiresTheSameLocalBuild()
    {
        using (var archive = ZipFile.OpenRead(Path.Combine(paths.LibraryDirectory, item.FileName)))
        {
            Assert.Equal(2, archive.Entries.Count);
            using var reader = new StreamReader(archive.GetEntry(item.Unit.Target)!.Open());
            Assert.DoesNotContain("Full Player.exe", reader.ReadToEnd());
        }
        Assert.Null(session.ListLocally(item, new("달", "개발자", "개인용")).Problem);
        File.Delete(Path.Combine(paths.LibraryDirectory, item.FileName));
        Directory.Delete(Path.Combine(paths.Root, "player-links"), true);
        var offer = Assert.Single(session.MarketContents().Items);
        Assert.Null(session.Collect(offer).Problem);
        Assert.Null(session.StoreContent(project.Folder, new("stories/시장")).Problem);
        var parts = session.StudioContents().Items;
        Assert.NotNull(session.Assemble(temp.Root, "작품", parts).Problem);
        Assert.False(Directory.Exists(Path.Combine(temp.Root, "작품")));
        var copy = Path.Combine(temp.Root, "elsewhere.exe");
        File.WriteAllText(copy, "wrong");
        Assert.NotNull(session.ConnectPlayer(item.Player!, copy));
        File.Copy(exe, copy, true);
        Assert.Null(session.ConnectPlayer(item.Player!, copy));
        var made = session.Assemble(temp.Root, "작품", parts).Project!;
        Assert.Equal("0.6", made.Player);
        Assert.Equal(item.Player, Restart().SelectedPlayer(made).Template);
        Assert.Contains(item.Id, File.ReadAllText(Path.Combine(made.Folder, "ked-sources.json")));
        Assert.Null(session.RegisterPlayer("other", "1.0.0", "0.6", exe).Problem);
        Assert.NotNull(session.Assemble(temp.Root, "둘", session.StudioContents().Items).Problem);
    }

    [Fact]
    public void RejectsIncompatibleOrUntrustedDeclarations()
    {
        var old = session.RegisterPlayer("old", "5.0.0", "0.5", exe).Item!;
        Assert.Null(session.ApplyContent(project.Folder, old).Problem);
        Assert.NotNull(session.SelectPlayer(project, session.SelectedPlayer(project), old.Player));
        Assert.False(File.Exists(Path.Combine(project.Folder, "ked-player.json")));
        Assert.NotNull(session.RegisterPlayer("../escape", "1.0.0", "0.6", exe).Problem);
        Assert.NotNull(session.RegisterPlayer("test", "1.0.0", "0.6", exe + ".cmd").Problem);
        Assert.NotNull(session.RegisterPlayer(PlayerTemplate.BuiltIn, "1.0.0", "0.6", exe).Problem);
        Assert.NotNull(session.StorePlayer(item.Player! with { Format = "unknown" }).Problem);
        Assert.NotNull(session.StorePlayer(item.Player! with { Version = "1.2" }).Problem);
        Assert.NotNull(session.StorePlayer(PlayerTemplate.Standard(new(0, 6, 1)) with { ProjectVersion = "9.0" }).Problem);
        string path = Path.Combine(project.Folder, old.Unit.Target);
        File.WriteAllText(path, File.ReadAllText(path).Replace("{", """{"run":"cmd.exe","args":"--more","""));
        Assert.NotNull(session.StoreContent(project.Folder, old.Unit).Problem);
    }

    [Fact]
    public void PreventsStaleSwitchAndDoesNotSendToAnUnknownRunningPlayer()
    {
        var stale = session.SelectedPlayer(project);
        Choose();
        Assert.NotNull(session.SelectPlayer(project, stale, null));
        var current = session.SelectedPlayer(project);
        using (File.Open(Path.Combine(project.Folder, PlayerLink.LockFileName), FileMode.Create, FileAccess.Write, FileShare.None))
        {
            Assert.NotNull(session.SelectPlayer(project, current, null));
            Assert.False(session.Play("시장").Ok);
            Assert.False(File.Exists(Path.Combine(project.Folder, PlayerLink.RequestFileName)));
        }
        starter.ExitsAtOnce = false;
        Assert.True(session.Play("시장").Ok);
        Assert.NotNull(session.SelectPlayer(project, current, null));
        using (File.Open(Path.Combine(project.Folder, PlayerLink.LockFileName), FileMode.Open, FileAccess.Write, FileShare.None))
            Assert.Equal(PlayOutcome.Requested, session.Play("시장").Outcome);
    }

    [Fact]
    public void MalformedSelectionCanBeResetWithoutRunningIt()
    {
        var file = Path.Combine(project.Folder, "ked-player.json");
        File.WriteAllText(file, """{"format":"ked-player-selection/1","template":null,"run":"cmd.exe"}""");
        Assert.False(session.Play("시장").Ok);
        Assert.Empty(starter.Started);
        Assert.Null(session.SelectPlayer(project, session.SelectedPlayer(project), null));
        Assert.Null(session.SelectedPlayer(project).Problem);
    }
}
