namespace Kl.Core.Tests;

public sealed partial class TemplateIntegrationTests
{
    [Fact]
    public void UserTemplateVersionsAreIndependentAndExplicitlyApplied()
    {
        TemplateFixture.EnableEditor(classic);
        var game = Install(classic);
        var project = Create(game);
        var initial = session.SelectedPlayer(project);
        var doc = session.OpenDialogue(project, initial).Document!;
        doc.Draft.Change(new(Bottom: 60));
        Assert.Null(session.SaveDialogue(doc));
        var item = session.CreateUserTemplate(game, "나의 Classic");
        Assert.Equal(item, Assert.Single(NewSession().UserTemplates()));
        var draft = session.BeginEdit("Classic", item);
        var image = DialoguePicture.Read(Picture("all"));
        SaveTransfer(draft, new(image, 76, 32));
        session.CompleteEdit(draft, 0);
        Assert.Empty(session.Releases(item));
        var first = session.PublishTemplate(item);
        var other = session.CreateTemplateProject(game, temp.Sub("others"), "다른 작품", release: first).Project!;
        Assert.Equal(first, LauncherSession.SelectedLayout(other.Folder));
        Assert.Null(LauncherSession.SelectedLayout(project.Folder));
        Assert.Null(session.ChangeTemplateVersion(project, initial, game, first));
        DialogueValues Values(ProjectView p) => DialogueData.Read(p.Folder, game.Dialogue!).Values;
        Assert.Equal(image.Hash, Values(project).Image?.Hash);
        string[] Snapshot() => Directory.GetFiles(other.Folder, "*", SearchOption.AllDirectories)
            .Order().Select(path => path + CastingFile.Hash(File.ReadAllBytes(path))).ToArray();
        var before = Snapshot();
        draft = session.BeginEdit("Classic", item);
        SaveTransfer(draft, new(Bottom: 88));
        session.CompleteEdit(draft, 0);
        var second = session.PublishTemplate(item);
        Assert.Equal(2, second.Number);
        Assert.Equal(76, Values(project).Bottom);
        Assert.Equal(first, LauncherSession.SelectedLayout(project.Folder));
        Assert.Null(session.ChangeTemplateVersion(project, session.SelectedPlayer(project), game, second));
        Assert.Equal(88, Values(project).Bottom);
        Assert.Null(Values(project).Image);
        Assert.Equal(76, Values(other).Bottom);
        Assert.Equal(before, Snapshot());
        var restarted = NewSession();
        Assert.Equal(first, LauncherSession.SelectedLayout(other.Folder));
        Assert.Equal(second, LauncherSession.SelectedLayout(project.Folder));
        Assert.Equal(second, restarted.Releases(item).First());
        var review = restarted.ReviewDistribution(other.Folder);
        Assert.Null(review.Problem);
        var zip = restarted.ExportDistribution(review.Review!.ConfirmTerms(), temp.Root, "독립 배포");
        Assert.Null(zip.Problem);
        var unpack = temp.Sub("unpack");
        System.IO.Compression.ZipFile.ExtractToDirectory(zip.File!, unpack);
        var config = Assert.Single(Directory.GetFiles(unpack, "overrides.json", SearchOption.AllDirectories));
        var content = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(config)!, "../.."));
        Assert.True(Values(other).Same(DialogueData.Read(content, game.Dialogue!).Values));
        Assert.Empty(Directory.GetFiles(unpack, "ked-layout.json", SearchOption.AllDirectories));
        Assert.Empty(Directory.GetFiles(unpack, "session.json", SearchOption.AllDirectories));
        Assert.Null(session.ChangeTemplateVersion(project, session.SelectedPlayer(project), game, first));
        Assert.Equal(76, Values(project).Bottom);
        Assert.Null(session.ChangeTemplateVersion(project, session.SelectedPlayer(project), game));
        Assert.Equal(60, Values(project).Bottom);
        Assert.Null(LauncherSession.SelectedLayout(project.Folder));
        Assert.Equal(initial.Binding, session.SelectedPlayer(project).Binding);
    }

    [Fact]
    public void RejectChangedReleaseAndWrongBaseBeforeProjectChanges()
    {
        TemplateFixture.EnableEditor(classic);
        var game = Install(classic);
        var project = Create(game);
        var pin = session.SelectedPlayer(project);
        var item = session.CreateUserTemplate(game, "하늘");
        var first = session.PublishTemplate(item);
        var wrong = first with { Template = item with { BaseVersion = "9.0.0" } };
        Assert.NotNull(session.ChangeTemplateVersion(project, pin, game, wrong));
        var file = Path.Combine(paths.Root, "user-templates", item.Id.ToString("N"), "v1", DialogueData.FileName);
        File.AppendAllText(file, " ");
        Assert.NotNull(session.ChangeTemplateVersion(project, pin, game, first));
        Assert.Null(LauncherSession.SelectedLayout(project.Folder));
        Assert.Equal(pin.Binding, session.SelectedPlayer(project).Binding);
        Assert.False(File.Exists(Path.Combine(project.Folder, DialogueData.FileName)));
    }
}
