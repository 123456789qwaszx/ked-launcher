using System.IO.Compression;
using System.Text.Json;

namespace Kl.Core.Tests;

public sealed partial class TemplateIntegrationTests
{
    private static void InventoryV2(string root)
    {
        var m = JsonSerializer.Deserialize<TemplateManifest>(File.ReadAllBytes(Manifest(root)), ContractJson.Options)!;
        var files = Directory.GetFiles(root, "*", SearchOption.AllDirectories)
            .Where(file => file != Manifest(root)).Order(StringComparer.Ordinal)
            .Select(file => new TemplateFile(Path.GetRelativePath(root, file).Replace(Path.DirectorySeparatorChar, '/'),
                CastingFile.Hash(File.ReadAllBytes(file)))).ToArray();
        File.WriteAllBytes(Manifest(root), JsonSerializer.SerializeToUtf8Bytes(m with { Files = files }, ContractJson.Options));
    }

    [Theory]
    [InlineData("classic")]
    [InlineData("cycle")]
    public void TemplateV2InstallsL08MaterialsAndRepairsWithoutChangingProject(string family)
    {
        var source = family == "classic" ? classic : cycle;
        var fixture = Path.Combine(AppContext.BaseDirectory, "l08", family);
        foreach (var part in new[] { "Starter", "sample-project" })
        {
            var target = Path.Combine(source, part);
            Directory.Delete(target, true);
            foreach (var file in Directory.GetFiles(fixture, "*", SearchOption.AllDirectories))
            {
                if (Path.GetFileName(file).StartsWith('.') || Path.GetFileName(file) == KedProject.FileName) continue;
                string dest = Path.Combine(target, Path.GetRelativePath(fixture, file));
                Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                File.Copy(file, dest);
            }
            File.Copy(Path.Combine(AppContext.BaseDirectory, "templates", family, "content/game/template-assets.json"),
                Path.Combine(target, "game/template-assets.json"));
        }
        InventoryV2(source);
        string zip = Path.Combine(temp.Root, "공통 견본.zip");
        ZipFile.CreateFromDirectory(source, zip);
        var package = Install(zip);
        var project = Create(package);
        var pin = project.Template;
        var manuscript = project.Story!.Manuscript!;
        File.AppendAllText(manuscript, " ");
        var changed = File.ReadAllBytes(manuscript);
        var dll = Path.Combine(paths.Root, "templates", pin.Id, pin.Version, "Player", "UnityPlayer.dll");
        File.WriteAllText(dll, "damaged");
        Assert.NotNull(session.InstallTemplate(zip).Problem);
        Assert.NotNull(session.InstallTemplate(zip, new string('0', 64)).Problem);
        Assert.Equal("damaged", File.ReadAllText(dll));
        Assert.Null(session.InstallTemplate(zip, pin.Fingerprint, default, pin.Id, pin.Version).Problem);
        Assert.Equal("unity", File.ReadAllText(dll));
        Assert.Equal(project.Manifest, KedProject.Read(project.Folder).Project!.Manifest);
        Assert.Equal(changed, File.ReadAllBytes(manuscript));
        Assert.Null(NewSession().SelectedPlayer(project).Problem);
    }

    [Theory]
    [InlineData("Starter/game/script/index.json", "ch_open", "ghost")]
    [InlineData("sample-project/game/script/index.json", "ch_open.progression.json", "../ch_open.progression.json")]
    [InlineData("Starter/story/project.vnproject.json", "chapters/", "../")]
    [InlineData("sample-project/story/chapters/sf_a.vnstory.json", "sf_a", "sf_b")]
    [InlineData("Starter/game/script/ch_open.progression.json", "ch_open", "wrong")]
    public void TemplateV2RejectsBrokenReferencesEvenWithValidHashes(string relative, string before, string after)
    {
        var file = Path.Combine(classic, relative);
        File.WriteAllText(file, File.ReadAllText(file).Replace(before, after));
        InventoryV2(classic);
        Assert.Contains(relative.Split('/')[0], session.InstallTemplate(classic).Problem);
        Assert.Empty(session.TemplateList());
    }

    [Theory]
    [InlineData("Starter/story/staging/.composed.json")]
    [InlineData("sample-project/story/exported/.delivered.json")]
    [InlineData("Starter/game/story/other/x.yarn")]
    [InlineData("sample-project/ked-project.json")]
    [InlineData("Notices.txt")]
    public void TemplateV2RejectsPrivateAndLegacyFiles(string relative)
    {
        var file = Path.Combine(classic, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, "{}");
        InventoryV2(classic);
        Assert.NotNull(session.InstallTemplate(classic).Problem);
        Assert.Empty(session.TemplateList());
    }

    [Fact]
    public async Task TemplateV2BundledRecoveryRequiresThePinnedVersionAndDigest()
    {
        var project = Create(Install(classic));
        var pin = project.Template;
        Assert.Null(session.RemoveTemplate(pin.Id, pin.Version));
        string original = File.ReadAllText(Manifest(classic));
        void Publish(string version)
        {
            File.WriteAllText(Manifest(classic), original.Replace("1.0.0", version));
            string feed = Directory.CreateDirectory(Path.Combine(paths.Root, "template-feed", pin.Id, "v" + version)).FullName;
            string zip = Path.Combine(feed, $"{pin.Id}-v{version}.zip");
            ZipFile.CreateFromDirectory(classic, zip);
            File.WriteAllText(Path.Combine(feed, "release.json"),
                Fake.Manifest(pin.Id, version, sha256: CastingFile.Hash(File.ReadAllBytes(zip))));
            File.WriteAllText(Path.Combine(feed, "ked-template.sha256"), CastingFile.Hash(File.ReadAllBytes(Manifest(classic))));
        }
        Publish("1.1.0");
        Assert.False(session.CanRestoreBundled(pin));
        Assert.Null((await session.RestoreBundledAsync(pin, default)).Package);
        Publish(pin.Version);
        Assert.True(session.CanRestoreBundled(pin));
        Assert.Null((await session.RestoreBundledAsync(pin with { Fingerprint = new string('0', 64) }, default)).Package);
        Assert.Empty(session.TemplateList());
        Assert.Null((await session.RestoreBundledAsync(pin, default)).Problem);
        Assert.Equal(pin.Version, Assert.Single(session.TemplateList()).Version);
        Assert.Null(session.SelectedPlayer(project).Problem);
    }

    [Fact]
    public void TemplateV2RecoveryHandlesBothSidesOfPublication()
    {
        var game = Install(classic);
        var parent = Path.Combine(paths.Root, "templates", game.Manifest.TemplateId);
        var folder = Path.Combine(parent, game.Manifest.Version);
        var backup = Path.Combine(parent, ".repair-" + game.Manifest.Version);
        Directory.Move(folder, backup);
        Assert.Equal(game.Fingerprint, Assert.Single(NewSession().TemplateList()).Package!.Fingerprint);
        Assert.False(Directory.Exists(backup));
        Directory.CreateDirectory(backup);
        Assert.Equal(game.Fingerprint, Assert.Single(NewSession().TemplateList()).Package!.Fingerprint);
        Assert.False(Directory.Exists(backup));
    }

    [Fact]
    public void TemplateV2CannotApplyAnUpdateWithUnresolvedSchedule()
    {
        var project = Create(Install(cycle));
        var selection = session.SelectedPlayer(project);
        File.WriteAllText(Manifest(cycle), File.ReadAllText(Manifest(cycle)).Replace("1.0.0", "1.2.0"));
        var next = Install(cycle);
        File.WriteAllText(Path.Combine(project.Folder, TemplateContent.Schedule), """[{"Id":"day","ChapterId":"missing"}]""");
        Assert.Contains("missing", session.ChangeTemplateVersion(project, selection, next));
        Assert.Equal(project.Manifest, KedProject.Read(project.Folder).Project!.Manifest);
    }
}
