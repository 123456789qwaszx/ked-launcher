using System.Text.Json;
namespace Kl.Core.Tests;

public sealed partial class TemplateIntegrationTests
{
    private static void SaveTransfer(LauncherSession.Transfer edit, DialogueValues next)
    {
        var root = Path.Combine(edit.Folder, "draft");
        var data = DialogueData.Read(root, edit.Source.Draft.Design.Spec).Write(root, next);
        var result = new EditResult(edit.Request.SessionId, 1, data.Revision);
        File.WriteAllBytes(Path.Combine(edit.Folder, "result.json"), JsonSerializer.SerializeToUtf8Bytes(result, PlayerTemplate.Json));
    }

    [Fact]
    public void ExternalDraftLocksAndChecksBeforeImport()
    {
        TemplateFixture.EnableEditor(classic);
        var item = session.CreateUserTemplate(Install(classic), "여름 사본");
        LauncherSession.Transfer Start() => session.BeginEdit("Classic", item);
        var edit = Start();
        Assert.Throws<InvalidOperationException>(() => Start());
        Assert.Throws<IOException>(() => NewSession().BeginEdit("Classic", item));
        Assert.Throws<InvalidOperationException>(() => session.PublishTemplate(item));
        Assert.NotNull(session.RemoveTemplate(item.BaseId, item.BaseVersion));
        session.CompleteEdit(edit, 0);
        Assert.False(Directory.Exists(edit.Folder));
        Assert.Throws<InvalidDataException>(() => session.BeginEdit("Classic", item with { BaseVersion = "2.0.0" }));
        edit = Start();
        SaveTransfer(edit, new(DialoguePicture.Read(Picture("all")), 71, 32));
        session.CompleteEdit(edit, 0);
        Assert.Equal(71, NewSession().OpenUserTemplate(item).Draft.Saved.Bottom);
        edit = Start();
        SaveTransfer(edit, new(Bottom: 99));
        Assert.Throws<IOException>(() => session.CompleteEdit(edit, 1));
        Assert.NotNull(NewSession().PendingEdits());
        Assert.True(File.Exists(Path.Combine(edit.Folder, "result.json")));
        Assert.Equal(71, session.OpenUserTemplate(item).Draft.Saved.Bottom);
        edit = Start();
        SaveTransfer(edit, new(Bottom: 98));
        var external = session.OpenUserTemplate(item);
        external.Draft.Change(new(Bottom: 84));
        Assert.Null(session.SaveExample(external));
        Assert.Throws<IOException>(() => session.CompleteEdit(edit, 0));
        Assert.Equal(84, session.OpenUserTemplate(item).Draft.Saved.Bottom);
        Assert.Empty(session.Releases(item));
    }
}
