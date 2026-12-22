using System.IO.Compression;
using System.Text.Json;

namespace Kl.Core.Tests;

public sealed class TemplateIntegrationTests : IDisposable
{
    private readonly TempFolder temp = new();
    private readonly LauncherPaths paths;
    private readonly LauncherSession session;
    private readonly FakeStarter starter = new();
    private readonly string classic, cycle;

    public TemplateIntegrationTests()
    {
        paths = new(temp.Sub("launcher"));
        session = NewSession();
        classic = Package("classic");
        cycle = Package("cycle");
        File.WriteAllText(Path.Combine(temp.Sub("launcher/export"), "KedStart.exe"), "stub");
    }

    private LauncherSession NewSession() => new(paths, new ToolsFile("owner", [Fake.Tool]),
        new FolderReleaseSource(temp.Root), starter, new(0, 8, 2));

    public void Dispose() => temp.Dispose();

    private string Package(string game)
    {
        string source = Path.Combine(TemplateContractTests.Fixtures, game);
        string root = temp.Sub(game);
        void Write(string relative, string value)
        {
            string file = Path.Combine(root, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, value);
        }
        File.Copy(Path.Combine(source, TemplateManifest.FileName), Path.Combine(root, TemplateManifest.FileName));
        Write("Player/KedPlayer.exe", "test-player");
        Write("Player/UnityPlayer.dll", "unity");
        Write("Player/GameAssembly.dll", "il2cpp");
        Write("Player/KedPlayer_Data/globalgamemanagers", game);
        Write("Notices.txt", "Test only\n");
        string content = Path.Combine(source, "content");
        foreach (var file in Directory.GetFiles(content, "*", SearchOption.AllDirectories))
        foreach (var prefix in new[] { "sample-project", "Starter" })
            Write(prefix + "/" + Path.GetRelativePath(content, file), File.ReadAllText(file));
        return root;
    }

    private InstalledTemplate Install(string source)
    {
        var result = session.InstallTemplate(source);
        Assert.Null(result.Problem);
        return Assert.IsType<InstalledTemplate>(result.Package);
    }

    private ProjectView Create(InstalledTemplate installed, string name = "나의 작품", bool sample = false)
    {
        var read = session.CreateTemplateProject(installed, temp.Root, name, sample);
        Assert.Null(read.Problem);
        var project = session.OpenProject(read.Project!.Folder).Project!;
        Assert.True(session.SelectStory(project.Folder, installed.Manifest.Story));
        return project;
    }

    private static string Manifest(string root) => Path.Combine(root, TemplateManifest.FileName);

    [Fact]
    public void FolderZipExpectedDigestParallelVersionsAndNoSilentFallback()
    {
        var a = Install(classic);
        var project = Create(a);
        Assert.Null(session.InstallTemplate(cycle, a.Fingerprint).Package);
        var zip = Path.Combine(temp.Root, "cycle.zip");
        ZipFile.CreateFromDirectory(cycle, zip);
        var b = Install(zip);
        var pin = session.SelectedPlayer(project);
        Assert.Null(pin.Problem);
        Assert.NotNull(session.ChangeTemplateVersion(project, pin, b));
        Assert.NotNull(session.SelectPlayer(project, pin, null));
        Assert.Null(session.OpenProject(Path.Combine(paths.Root, "templates", a.Manifest.TemplateId, "1.0.0", "Starter")).Project);
        File.AppendAllText(Manifest(classic), " ");
        Assert.NotNull(session.InstallTemplate(classic).Problem);
        File.WriteAllText(Manifest(classic), File.ReadAllText(Manifest(classic)).Replace("1.0.0", "1.1.0"));
        var update = Install(classic);
        Assert.Equal(3, session.TemplateList().Count);
        Assert.Equal(pin.Binding, NewSession().SelectedPlayer(project).Binding);
        Assert.Null(session.ChangeTemplateVersion(project, pin, update));
        var changed = session.SelectedPlayer(project);
        Assert.Equal(pin.Binding! with { Version = "1.1.0", Fingerprint = update.Fingerprint }, changed.Binding);
        Assert.NotNull(session.ChangeTemplateVersion(project, pin, a));
        Assert.Null(session.RemoveTemplate(a.Manifest.TemplateId, "1.1.0"));
        Assert.NotNull(session.PlaybackStatus(project).Problem);
        Assert.False(session.StartGame(project.Folder, "classic").Ok);
        Assert.Null(session.InstallTemplate(classic, update.Fingerprint).Problem);
        Assert.Null(session.PlaybackStatus(project).Problem);
        File.Delete(Path.Combine(project.Folder, "ked-player.json"));
        Assert.NotNull(session.PlaybackStatus(project).Problem);
        Assert.Empty(starter.Started);
    }

    [Theory]
    [InlineData("../escape")]
    [InlineData("C:/escape")]
    [InlineData("/rooted")]
    [InlineData("player/KedPlayer.exe")]
    [InlineData("Player/KedPlayer.exe")]
    [InlineData("Player/aux")]
    [InlineData("unlisted")]
    [InlineData("Player/symlink")]
    public void BadZipNeverPublishes(string path)
    {
        string zip = Path.Combine(temp.Root, "bad.zip");
        ZipFile.CreateFromDirectory(cycle, zip);
        using (var file = ZipFile.Open(zip, ZipArchiveMode.Update))
        {
            var entry = file.CreateEntry(path);
            if (path.EndsWith("symlink")) entry.ExternalAttributes = unchecked((int)0xa1ff0000);
        }
        Assert.NotNull(session.InstallTemplate(zip).Problem);
        Assert.Empty(session.TemplateList());
        Assert.False(File.Exists(Path.Combine(paths.Root, "templates", "escape")));
    }

    [Fact]
    public void InterruptedCancelledFullDiskAndCorruptSourcesLeaveNoInstall()
    {
        string stage = temp.Sub("launcher/templates/.incoming-" + Guid.NewGuid().ToString("N"));
        string other = temp.Sub("launcher/templates/.incoming-keep");
        NewSession();
        Assert.False(Directory.Exists(stage));
        Assert.True(Directory.Exists(other));
        Assert.NotNull(session.InstallTemplate(classic, cancellation: new(true)).Problem);
        var store = new TemplateStore(paths, default) { AvailableSpace = _ => 1 };
        Assert.Throws<IOException>(() => store.Install(classic, null, default));
        File.AppendAllText(Path.Combine(classic, "Player", "UnityPlayer.dll"), "X");
        Assert.NotNull(session.InstallTemplate(classic).Problem);
        File.Delete(Path.Combine(cycle, "Notices.txt"));
        Assert.NotNull(session.InstallTemplate(cycle).Problem);
        if (!OperatingSystem.IsWindows())
        {
            File.CreateSymbolicLink(Path.Combine(cycle, "Notices.txt"), Path.Combine(classic, "Notices.txt"));
            Assert.NotNull(session.InstallTemplate(cycle).Problem);
        }
        Assert.Empty(session.TemplateList());
        Assert.Single(Directory.GetDirectories(Path.Combine(paths.Root, "templates")));
    }

    [Fact]
    public void TwoSampleCopiesAndSaveAsGetSeparateIdentities()
    {
        var installed = Install(classic);
        var a = Create(installed, "작품 A", true);
        var b = Create(installed, "작품 B", true);
        const string line = "game/story/classic/open.yarn";
        var text = File.ReadAllText(Path.Combine(b.Folder, line));
        File.WriteAllText(Path.Combine(a.Folder, line), text.Replace("안녕", "반가워"));
        var c = session.SaveProjectCopy(a, temp.Root, "작품 C").Project!;
        var pins = new[] { a, b, c }.Select(p => session.SelectedPlayer(p).Binding!).ToArray();
        Assert.Equal(3, pins.Select(p => p.ProjectId).Distinct().Count());
        Assert.Equal(3, pins.Select(p => p.TargetId).Distinct().Count());
        Assert.Equal(text, File.ReadAllText(Path.Combine(b.Folder, line)));
        Assert.Contains("반가워", File.ReadAllText(Path.Combine(c.Folder, line)));
        Assert.Equal(installed.Fingerprint, Install(classic).Fingerprint);
    }
}
