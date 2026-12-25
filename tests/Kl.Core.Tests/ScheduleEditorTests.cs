using System.IO.Compression;
using System.Text.Json.Nodes;

namespace Kl.Core.Tests;

public sealed partial class TemplateIntegrationTests
{
    [Fact]
    public void ScheduleEditsRoundTripIntoCopyAndDistributionWithoutChangingIdentity()
    {
        var example = session.OpenExample("Cycle");
        TemplateFixture.EnableEditor(cycle, example.Draft.Design.Spec);
        var project = Create(Install(cycle));
        var choice = session.SelectedPlayer(project);
        var doc = session.OpenDialogue(project, choice).Document!;
        var draft = doc.Draft;
        var file = Path.Combine(project.Folder, DialogueData.FileName);
        Assert.Throws<ArgumentOutOfRangeException>(() => draft.Change(new(DateTop: 221)));
        Assert.Throws<ArgumentOutOfRangeException>(() => draft.Change(new(InitialRapport: -1)));
        draft.Change(new(Bottom: 77));
        example.Draft.Change(new(Size: 31, DateTop: 100, InitialRapport: 2));
        Assert.Null(session.SaveExample(example));
        Assert.True(session.HasExample(doc));
        Assert.Null(session.ImportExample(doc));
        Assert.False(File.Exists(file));
        draft.Undo();
        Assert.Equal(new DialogueValues(Bottom: 77), draft.Current);
        draft.Redo();
        Assert.Equal(new DialogueValues(Bottom: 77, Size: 31, DateTop: 100, InitialRapport: 2), draft.Current);
        Assert.Null(session.SaveDialogue(doc));
        var saved = File.ReadAllBytes(file);
        Assert.Equal(choice.Binding, session.SelectedPlayer(project).Binding);
        Assert.Equal(draft.Current, session.OpenDialogue(project, choice).Document!.Draft.Saved);
        var copy = session.SaveProjectCopy(project, temp.Root, "사본").Project!;
        Assert.Equal(saved, File.ReadAllBytes(Path.Combine(copy.Folder, DialogueData.FileName)));
        Assert.NotEqual(choice.Binding!.ProjectId, session.SelectedPlayer(copy).Binding!.ProjectId);
        var (review, problem) = session.ReviewDistribution(project.Folder, "story");
        Assert.Null(problem);
        var zip = session.ExportDistribution(review!, temp.Root, "배포본");
        Assert.Null(zip.Problem);
        using var archive = ZipFile.OpenRead(zip.File!);
        var config = Assert.Single(archive.Entries, e => e.FullName.EndsWith(DialogueData.FileName));
        using var input = config.Open();
        using var exported = new MemoryStream();
        input.CopyTo(exported);
        Assert.Equal(saved, exported.ToArray());
        draft.Change(draft.Current with { DateTop = 40, InitialRapport = 0 });
        Assert.Null(session.SaveDialogue(doc));
        var json = JsonNode.Parse(File.ReadAllBytes(file))!.AsObject();
        Assert.False(json.ContainsKey("initialRapport") || json.ContainsKey("dateTop"));
        Assert.Equal(31, (int)json["dialogue"]!["size"]!);
    }

    [Fact]
    public void OnlyDeclaredFieldsAreEditableAndUnknownKeysSurvive()
    {
        var spec = session.OpenExample("Cycle").Draft.Design.Spec;
        TemplateFixture.EnableEditor(classic, spec);
        Assert.Null(session.InstallTemplate(classic).Package);
        TemplateFixture.EnableEditor(cycle, spec with { InitialRapport = null });
        var project = Create(Install(cycle));
        var path = Path.Combine(project.Folder, DialogueData.FileName);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, """{"formatVersion":1,"dialogue":{},"initialRapport":1}""");
        var doc = session.OpenDialogue(project, session.SelectedPlayer(project)).Document!;
        Assert.NotNull(doc.Warning);
        Assert.Throws<ArgumentOutOfRangeException>(() => doc.Draft.Change(new(InitialRapport: 2)));
        doc.Draft.Change(new(DateTop: 65));
        Assert.Null(session.SaveDialogue(doc));
        Assert.Equal(1, (int)JsonNode.Parse(File.ReadAllBytes(path))!["initialRapport"]!);
        Assert.Null(session.ReviewDistribution(project.Folder, "story").Review);
        Assert.True(new DialogueResult("dialogue", doc.Revision, "rejected", "dateTop", "Invalid offset").Valid());
    }
}
