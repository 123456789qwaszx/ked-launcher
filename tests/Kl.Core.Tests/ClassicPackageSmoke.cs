using System.IO.Compression;
namespace Kl.Core.Tests;

public sealed partial class TemplateIntegrationTests
{
    [ClassicFact]
    public void InstalledClassicRoundTrip()
    {
        var source = Environment.GetEnvironmentVariable("KED_TE_CLASSIC") ?? throw new InvalidOperationException();
        var output = Environment.GetEnvironmentVariable("KED_TE_OUTPUT")!;
        File.Copy(Environment.GetEnvironmentVariable("KED_TE_START")!, Path.Combine(paths.Root, "export/KedStart.exe"), true);
        var live = new LauncherSession(paths, new ToolsFile("owner", [Fake.Tool]),
            new FolderReleaseSource(temp.Root), starter, new(0, 9, 1));
        var installed = live.InstallTemplate(source);
        Assert.Null(installed.Problem);
        var game = installed.Package!;
        var item = live.CreateUserTemplate(game, "여름 사본");
        var edit = live.BeginEdit("Classic", item);
        SaveTransfer(edit, new(Bottom: 112, Size: 36));
        live.CompleteEdit(edit, 0);
        var first = live.PublishTemplate(item);
        var a = live.CreateTemplateProject(game, temp.Root, "여름 A", release: first);
        Assert.Null(a.Problem);
        var b = live.CreateTemplateProject(game, temp.Root, "여름 B", release: first).Project!;
        edit = live.BeginEdit("Classic", item);
        SaveTransfer(edit, new(Bottom: 175, Size: 42));
        live.CompleteEdit(edit, 0);
        var second = live.PublishTemplate(item);
        var project = a.Project!;
        Assert.Null(live.ChangeTemplateVersion(project, live.SelectedPlayer(project), game, second));
        Assert.Equal(first, LauncherSession.SelectedLayout(b.Folder));
        foreach (var p in new[] { b, project })
        {
            var review = live.ReviewDistribution(p.Folder, KedProject.StoryFolderName);
            Assert.Null(review.Problem);
            var zip = live.ExportDistribution(review.Review!, temp.Root, p.Name);
            Assert.Null(zip.Problem);
            var root = Path.Combine(output, p.Name);
            ZipFile.ExtractToDirectory(zip.File!, root);
            var launch = GameStart.Prepare(root);
            var data = DialogueData.Read(launch.ArgumentList[1], game.Dialogue!);
            Assert.Equal(p == b ? 112 : 175, data.Values.Bottom);
        }
    }
}

public sealed class ClassicFactAttribute : FactAttribute
{
    public ClassicFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("KED_TE_CLASSIC") == null)
            Skip = "Requires KED_TE_CLASSIC, KED_TE_OUTPUT and KED_TE_START";
    }
}
