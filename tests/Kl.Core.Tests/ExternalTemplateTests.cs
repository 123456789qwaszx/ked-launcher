using System.Text.Json;
namespace Kl.Core.Tests;

public sealed partial class TemplateIntegrationTests
{
    private static void SaveTransfer(LauncherSession.Transfer edit, DialogueValues next)
    {
        var root = Path.Combine(edit.Folder, "draft");
        var data = DialogueData.Read(root, edit.Source.Draft.Design.Spec).Write(root, next);
        var result = new EditResult(edit.Request.SessionId, 1, data.Revision);
        File.WriteAllBytes(Path.Combine(edit.Folder, "result.json"), JsonSerializer.SerializeToUtf8Bytes(result, ContractJson.Options));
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
        var result = Path.Combine(edit.Folder, "result.json");
        File.WriteAllText(result, File.ReadAllText(result).Replace(edit.Request.SessionId, Guid.NewGuid().ToString("N")));
        Assert.Throws<InvalidDataException>(() => session.CompleteEdit(edit, 0));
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

    [Fact]
    public async Task PracticeIsSeparateAndPreservesExistingRules()
    {
        var practice = session.OpenExample("Cycle");
        practice.Draft.Change(new(InitialRapport: 2));
        Assert.Null(session.SaveExample(practice));
        Assert.Contains("설치", await session.EditTemplateAsync("Cycle", null));
        var edit = session.BeginEdit("Cycle", null);
        SaveTransfer(edit, new(DateTop: 110, InitialRapport: 2));
        session.CompleteEdit(edit, 0);
        Assert.Equal(new DialogueValues(DateTop: 110, InitialRapport: 2), NewSession().OpenExample("Cycle").Draft.Saved);
        Assert.Empty(session.UserTemplates());
        Assert.Equal(new DialogueValues(), session.OpenExample("Classic").Draft.Saved);
        edit = session.BeginEdit("Cycle", null);
        SaveTransfer(edit, new(DateTop: 111, InitialRapport: 1));
        Assert.Throws<InvalidDataException>(() => session.CompleteEdit(edit, 0));
        Assert.Equal(110, session.OpenExample("Cycle").Draft.Saved.DateTop);
    }
}
