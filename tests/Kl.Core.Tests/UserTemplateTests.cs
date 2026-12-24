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
        var draft = session.OpenUserTemplate(item);
        var image = DialoguePicture.Read(Picture("all"));
        draft.Draft.Change(new(image, 76, 32));
        Assert.Null(session.SaveExample(draft));
        Assert.Empty(session.Releases(item));
        var first = session.PublishTemplate(item);
        var other = session.CreateTemplateProject(game, temp.Sub("others"), "다른 작품", release: first).Project!;
        Assert.Equal(first, LauncherSession.SelectedLayout(other.Folder));
        Assert.Null(LauncherSession.SelectedLayout(project.Folder));
        Assert.Null(session.ChangeTemplateVersion(project, initial, game, first));
        DialogueValues Values(ProjectView p) => DialogueData.Read(p.Folder, game.Dialogue!).Values;
        Assert.Equal(image.Hash, Values(project).Image?.Hash);
        draft.Draft.Change(new(Bottom: 88));
        Assert.Null(session.SaveExample(draft));
        var second = session.PublishTemplate(item);
        Assert.Equal(2, second.Number);
        Assert.Equal(76, Values(project).Bottom);
        Assert.Equal(first, LauncherSession.SelectedLayout(project.Folder));
        Assert.Null(session.ChangeTemplateVersion(project, session.SelectedPlayer(project), game, second));
        Assert.Equal(88, Values(project).Bottom);
        Assert.Null(Values(project).Image);
        Assert.Equal(76, Values(other).Bottom);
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
