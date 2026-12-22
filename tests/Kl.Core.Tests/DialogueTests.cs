using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Kl.Core.Tests;

public sealed partial class TemplateIntegrationTests
{
    private static string Example(string name) => Path.Combine(TemplateFixture.Dialogue, name);
    private static string Picture(string name) => Directory.GetFiles(Path.Combine(Example(name), "game/ui/images")).Single();

    [Fact]
    public void DialogueSamplesShareStableKeysAndDetectBrokenPng()
    {
        var spec = DialogueData.Descriptor(TemplateFixture.Dialogue, true);
        foreach (string name in new[] { "inherit", "all", "reset-size" })
        {
            var data = DialogueData.Read(Example(name), spec);
            var reply = JsonSerializer.Deserialize<DialogueResult>(File.ReadAllBytes(Path.Combine(Example(name), "design.json")), PlayerTemplate.Json)!;
            Assert.True(reply.Valid());
            Assert.Equal(reply.Digest, data.Revision);
            Assert.Equal(name == "inherit" ? null : 76, data.Values.Bottom);
            Assert.Equal(name == "all" ? 32 : null, data.Values.Size);
            Assert.Equal(name != "inherit", data.Values.Image != null);
        }
        Assert.Throws<InvalidDataException>(() => DialogueData.Read(Example("reject"), spec));
        Assert.Throws<InvalidDataException>(() => DialoguePicture.Read(Picture("reject")));
    }

    [Fact]
    public void DialogueSaveRestoresOnlyOneFieldCopiesIdsAndExportsReferencedImage()
    {
        TemplateFixture.EnableEditor(classic);
        var project = Create(Install(classic));
        var pin = session.SelectedPlayer(project);
        var doc = session.OpenDialogue(project, pin).Document!;
        var draft = doc.Draft;
        var image = DialoguePicture.Read(Picture("all"));
        string root = project.Folder;
        var config = Path.Combine(root, DialogueData.FileName);
        draft.Change(new(image, 76, 32));
        Assert.True(draft.Dirty);
        Assert.Null(session.SaveDialogue(doc));
        Assert.False(draft.Dirty);
        Assert.Equal(File.ReadAllBytes(Path.Combine(Example("all"), DialogueData.FileName)), File.ReadAllBytes(config));
        string first = doc.Revision;
        var other = session.OpenDialogue(project, pin).Document!;
        draft.Change(draft.Current with { Size = 27 });
        Assert.Null(session.SaveDialogue(doc));
        Assert.Equal(File.ReadAllBytes(Path.Combine(Example("reset-size"), DialogueData.FileName)), File.ReadAllBytes(config));
        Assert.NotEqual(first, doc.Revision);
        other.Draft.Change(new(Bottom: 99));
        Assert.Contains("외부", session.SaveDialogue(other));
        var previous = doc.Revision;
        var original = Path.Combine(root, DialogueData.ImagePath(image.Hash));
        string same = Path.Combine(temp.Root, image.Name);
        File.WriteAllBytes(same, draft.Design.Plate.Bytes);
        var replacement = DialoguePicture.Read(same);
        draft.Change(draft.Current with { Image = replacement });
        Assert.Null(session.SaveDialogue(doc));
        Assert.True(File.Exists(original));
        Assert.NotEqual(previous, doc.Revision);
        draft.Undo();
        Assert.True(draft.Dirty);
        Assert.Equal(image.Hash, draft.Current.Image!.Hash);
        draft.Redo();
        Assert.False(draft.Dirty);
        Assert.Equal(pin.Binding, session.SelectedPlayer(project).Binding);
        var copy = session.SaveProjectCopy(project, temp.Root, "사본").Project!;
        var clone = session.SelectedPlayer(copy).Binding!;
        Assert.NotEqual(pin.Binding!.ProjectId, clone.ProjectId);
        Assert.NotEqual(pin.Binding.TargetId, clone.TargetId);
        Assert.Equal(File.ReadAllBytes(config), File.ReadAllBytes(Path.Combine(copy.Folder, DialogueData.FileName)));
        var (review, problem) = session.ReviewDistribution(root, "classic");
        Assert.Null(problem);
        var zip = session.ExportDistribution(review!, temp.Root, "배포본");
        Assert.Null(zip.Problem);
        using var files = ZipFile.OpenRead(zip.File!);
        Assert.Single(files.Entries, x => x.FullName.EndsWith(DialogueData.FileName));
        Assert.Single(files.Entries, x => x.FullName.EndsWith(DialogueData.ImagePath(replacement.Hash)));
        Assert.DoesNotContain(files.Entries, x => x.FullName.EndsWith(DialogueData.ImagePath(image.Hash)) || x.FullName.Contains("Editor/"));
        File.WriteAllBytes(Path.Combine(root, DialogueData.ImagePath(replacement.Hash)), image.Bytes);
        Assert.Contains("지문", session.ReviewDistribution(root, "classic").Problem);
        Assert.NotNull(session.SaveProjectCopy(project, temp.Root, "깨진 사본").Problem);
    }

    [Theory]
    [InlineData("""{"formatVersion":1,"dialogue":{"image":"../box.png"}}""")]
    [InlineData("""{"formatVersion":1,"dialogue":{"size":32,"size":42}}""")]
    [InlineData("""{"formatVersion":1,"dialogue":{"bottom":361}}""")]
    [InlineData("""{"formatVersion":2,"dialogue":{}}""")]
    public void DialogueRefusesUnsafeSettingsWithoutWriting(string json)
    {
        TemplateFixture.EnableEditor(classic);
        var project = Create(Install(classic));
        var dir = Directory.CreateDirectory(Path.Combine(project.Folder, "game/ui"));
        string file = Path.Combine(dir.FullName, "overrides.json");
        File.WriteAllText(file, json);
        Assert.Null(session.OpenDialogue(project, session.SelectedPlayer(project)).Document);
        Assert.NotNull(session.CheckDistribution(project.Folder, "classic", false).Problem);
        Assert.Equal(json, File.ReadAllText(file));
    }

    [Fact]
    public void PreserveRetiredKeysButBlockUnknownDistributionAndProtectV0()
    {
        var legacy = Create(Install(cycle));
        Assert.Equal("이 버전에서는 대화 화면을 편집할 수 없습니다.", session.OpenDialogue(legacy, session.SelectedPlayer(legacy)).Problem);
        Assert.False(File.Exists(Path.Combine(legacy.Folder, DialogueData.FileName)));
        TemplateFixture.EnableEditor(classic);
        var project = Create(Install(classic), "다른 작품");
        var dir = Directory.CreateDirectory(Path.Combine(project.Folder, "game/ui"));
        string file = Path.Combine(dir.FullName, "overrides.json");
        File.WriteAllText(file, """{"formatVersion":1,"dialogue":{"removed":42},"rules":{"date":"a"}}""");
        var doc = session.OpenDialogue(project, session.SelectedPlayer(project)).Document!;
        Assert.NotNull(doc.Warning);
        doc.Draft.Change(new(Size: 37));
        Assert.Null(session.SaveDialogue(doc));
        var data = JsonNode.Parse(File.ReadAllBytes(file))!;
        Assert.Equal(42, (int)data["dialogue"]!["removed"]!);
        Assert.Equal("a", (string)data["rules"]!["date"]!);
        Assert.NotNull(session.ReviewDistribution(project.Folder, "classic").Problem);
    }
}
