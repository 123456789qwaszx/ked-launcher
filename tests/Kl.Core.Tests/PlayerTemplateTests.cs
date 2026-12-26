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
        new FolderReleaseSource(temp.Root), starter, new(0, 8, 2), locations: new(temp.Sub("locations")));

    public PlayerTemplateTests()
    {
        paths = new(temp.Sub("launcher"));
        session = Restart();
        exe = Path.Combine(temp.Sub("build one"), "Full Player.exe");
        File.WriteAllText(exe, "one");
        var installed = session.InstallTemplate(TemplateFixture.Package(temp, "classic")).Package!;
        var created = session.CreateTemplateProject(installed, temp.Root, "두 번째 밤");
        project = session.OpenProject(created.Project!.Folder).Project!;
        item = session.RegisterPlayer("new-player", "1.2.0", "0.6", exe).Item!;
    }

    public void Dispose() => temp.Dispose();

    private string Pinned => Path.Combine(paths.Root, "templates", project.Template.Id, project.Template.Version, "Player", "KedPlayer.exe");

    [Fact]
    public void OpensThePinnedPlayerAfterRestartWithoutAffectingOtherProjects()
    {
        var other = FakeProject.Make(temp.Root, "other");
        FakeProject.AddStory(other, "시장", game: true);
        string fallback = Path.Combine(temp.Root, "default.exe");
        File.WriteAllText(fallback, "default");
        new ProgramLocations(temp.Sub("locations")).Write("player", fallback);
        var reopened = Restart();
        Assert.Equal(PlayOutcome.Started, reopened.Play().Outcome);
        Assert.Equal((Pinned, Path.GetDirectoryName(Pinned)), Assert.Single(starter.Started));
        Assert.Equal(["--project", project.Folder, "--ked-launch", "previewStart"], Assert.Single(starter.Arguments));
        Assert.DoesNotContain(temp.Root, File.ReadAllText(Path.Combine(project.Folder, KedProject.FileName)));
        reopened.OpenProject(other);
        Assert.False(reopened.Play().Ok);
        reopened.OpenProject(project.Folder);
        File.AppendAllText(Pinned, "changed");
        Assert.False(reopened.Play().Ok);
        File.Delete(Pinned);
        Assert.False(reopened.Play().Ok);
        Assert.Single(starter.Started);
        Assert.NotNull(reopened.SelectPlayer(project, reopened.SelectedPlayer(project), null));
        Assert.False(reopened.Play().Ok);
    }

    [Fact]
    public void OfferContainsOnlyTheContractAndCannotReplaceInstalledTemplate()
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
        Assert.Null(session.StoreContent(project.Folder, new("story")).Problem);
        var parts = session.StudioContents().Items;
        Assert.NotNull(session.Assemble(temp.Root, "작품", parts).Problem);
        Assert.False(Directory.Exists(Path.Combine(temp.Root, "작품")));
        var copy = Path.Combine(temp.Root, "elsewhere.exe");
        File.WriteAllText(copy, "wrong");
        Assert.NotNull(session.ConnectPlayer(item.Player!, copy));
        File.Copy(exe, copy, true);
        Assert.Null(session.ConnectPlayer(item.Player!, copy));
        var selected = session.SelectedPlayer(project);
        Assert.NotNull(session.Assemble(temp.Root, "작품", parts, selected.Package).Problem);
        Assert.False(Directory.Exists(Path.Combine(temp.Root, "작품")));
        Assert.Equal(selected.Binding, session.SelectedPlayer(project).Binding);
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
        Directory.CreateDirectory(Path.Combine(project.Folder, ".ked"));
        File.AppendAllText(Path.Combine(project.Folder, KedProject.FileName), " ");
        Assert.NotEqual(stale.Revision, session.SelectedPlayer(project).Revision);
        Assert.NotNull(session.SelectPlayer(project, stale, null));
        var current = session.SelectedPlayer(project);
        using (File.Open(Path.Combine(project.Folder, PlayerLink.LockFileName), FileMode.Create, FileAccess.Write, FileShare.None))
        {
            Assert.NotNull(session.SelectPlayer(project, current, null));
            Assert.False(session.Play().Ok);
            Assert.False(File.Exists(Path.Combine(project.Folder, PlayerLink.RequestFileName)));
        }
        starter.ExitsAtOnce = false;
        Assert.True(session.Play().Ok);
        Assert.NotNull(session.SelectPlayer(project, current, null));
        using (File.Open(Path.Combine(project.Folder, PlayerLink.LockFileName), FileMode.Open, FileAccess.Write, FileShare.None))
            Assert.False(session.Play().Ok);
        Assert.False(File.Exists(Path.Combine(project.Folder, PlayerLink.RequestFileName)));
    }

    [Fact]
    public void MalformedProjectCannotRunOrResetToAnExternalPlayer()
    {
        var file = Path.Combine(project.Folder, KedProject.FileName);
        File.WriteAllText(file, """{"format":"ked-player-selection/1","template":null,"run":"cmd.exe"}""");
        Assert.False(session.Play().Ok);
        Assert.Empty(starter.Started);
        Assert.NotNull(session.SelectPlayer(project, session.SelectedPlayer(project), null));
        Assert.NotNull(session.SelectedPlayer(project).Problem);
        Assert.Contains("cmd.exe", File.ReadAllText(file));
    }
}
