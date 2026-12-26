using System.IO.Compression;

namespace Kl.Core.Tests;

public sealed class PinnedPlayerTests : IDisposable
{
    private readonly TempFolder temp = new();
    private readonly FakeStarter starter = new() { ExitsAtOnce = true };
    private readonly LauncherPaths paths;
    private readonly LauncherSession session;
    private readonly ProjectView project;

    private LauncherSession Restart() => new(paths, new ToolsFile("owner", [Fake.Tool]),
        new FolderReleaseSource(temp.Root), starter, new(0, 8, 2), locations: new(temp.Sub("locations")));

    public PinnedPlayerTests()
    {
        paths = new(temp.Sub("launcher"));
        session = Restart();
        var installed = session.InstallTemplate(TemplateFixture.Package(temp, "classic")).Package!;
        var created = session.CreateTemplateProject(installed, temp.Root, "두 번째 밤");
        project = session.OpenProject(created.Project!.Folder).Project!;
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
        Assert.Null(Assert.Single(reopened.ProjectRows()).TemplateProblem);
        Assert.Equal((Pinned, Path.GetDirectoryName(Pinned)), Assert.Single(starter.Started));
        Assert.Equal(["--project", project.Folder, "--ked-launch", "previewStart"], Assert.Single(starter.Arguments));
        Assert.DoesNotContain(temp.Root, File.ReadAllText(Path.Combine(project.Folder, KedProject.FileName)));
        reopened.OpenProject(other);
        Assert.False(reopened.Play().Ok);
        reopened.OpenProject(project.Folder);
        File.AppendAllText(Pinned, "changed");
        Assert.False(reopened.Play().Ok);
        File.Delete(Pinned);
        var row = reopened.ProjectRows().Single(r => r.Folder == project.Folder);
        Assert.NotNull(row.TemplateProblem);
        Assert.Equal(project.Template.Fingerprint, row.Binding!.Fingerprint);
        Assert.False(reopened.Play().Ok);
        Assert.Single(starter.Started);
    }

    [Fact]
    public void ProjectPlayerFilesCannotEnterTheLibraryOrOverrideThePin()
    {
        var unit = new ContentUnit("players/custom@1.0.0.json");
        Directory.CreateDirectory(Path.Combine(project.Folder, "players"));
        File.WriteAllText(Path.Combine(project.Folder, unit.Target), """{"run":"other.exe"}""");
        Assert.DoesNotContain(unit, session.ProjectContents(project.Folder).Items);
        Assert.NotNull(session.StoreContent(project.Folder, unit).Problem);
        Assert.True(session.Play().Ok);
        Assert.Equal(Pinned, Assert.Single(starter.Started).Item1);
    }

    [Fact]
    public void LibraryRejectsPlayerPackagesBeforeExtraction()
    {
        const string target = "players/custom@1.0.0.json";
        using var input = new MemoryStream();
        using (var zip = new ZipArchive(input, ZipArchiveMode.Create, true))
        {
            using (var payload = zip.CreateEntry(target).Open()) payload.Write("{}"u8);
            using var header = zip.CreateEntry("manifest.json").Open();
            var sha256 = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData("{}"u8));
            System.Text.Json.JsonSerializer.Serialize(header, new
            {
                format = "ked-content/1", target, files = new[] { new { path = target, size = 2, sha256 } }
            });
        }
        input.Position = 0;
        var error = Assert.Throws<InvalidDataException>(() => ContentPackage.Read(input, true));
        Assert.Contains("지원하지 않는 종류", error.Message);
    }

    [Fact]
    public void DetectsRevisionChangesAndDoesNotSendToAnUnknownRunningPlayer()
    {
        var stale = session.SelectedPlayer(project);
        Directory.CreateDirectory(Path.Combine(project.Folder, ".ked"));
        File.AppendAllText(Path.Combine(project.Folder, KedProject.FileName), " ");
        Assert.NotEqual(stale.Revision, session.SelectedPlayer(project).Revision);
        using (File.Open(Path.Combine(project.Folder, PlayerLink.LockFileName), FileMode.Create, FileAccess.Write, FileShare.None))
        {
            Assert.False(session.Play().Ok);
            Assert.False(File.Exists(Path.Combine(project.Folder, PlayerLink.RequestFileName)));
        }
        starter.ExitsAtOnce = false;
        Assert.True(session.Play().Ok);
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
        Assert.NotNull(session.SelectedPlayer(project).Problem);
        Assert.Contains("cmd.exe", File.ReadAllText(file));
    }
}
