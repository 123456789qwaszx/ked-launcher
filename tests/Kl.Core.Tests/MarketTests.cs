namespace Kl.Core.Tests;

public sealed class MarketTests : IDisposable
{
    private readonly TempFolder temp = new();
    private readonly LauncherPaths paths;
    private readonly LauncherSession session;
    private readonly string original;
    private readonly Listing info = new("달빛 아래", "나래", "개인 시험만 허용");
    private readonly LibraryItem manuscript;
    public MarketTests()
    {
        paths = new(temp.Sub("launcher"));
        session = new(paths, new ToolsFile("fake", [Fake.Tool]), new FolderReleaseSource(temp.Sub("source")), new FakeStarter(), new(0, 8, 2));
        original = FakeProject.Make(temp.Root, "draft");
        var story = FakeProject.AddStory(original, "moon");
        File.WriteAllText(Path.Combine(story, "project.vnproject.json"), """{"files":[]}""");
        manuscript = session.StoreContent(original, new("story")).Item!;
    }

    public void Dispose() => temp.Dispose();

    private MarketOffer Prepare()
    {
        Assert.Null(session.ListLocally(manuscript, info, confirmed: true).Problem);
        Assert.NotNull(session.ListLocally(manuscript, info, confirmed: true).Problem);
        File.Delete(Path.Combine(paths.LibraryDirectory, manuscript.FileName));
        return Assert.Single(session.MarketContents().Items);
    }

    [Fact]
    public void 외부_패키지와_작품_간_직접_복사도_창작자와_이용조건을_유지한다()
    {
        var offer = Prepare();
        string package = Path.Combine(paths.Root, "market", offer.Item.Id, "content.kedpack");
        var selected = LauncherSession.InspectPackage(package).Part!;
        Assert.Equal(info, selected.Source);
        string one = FakeProject.Make(temp.Root, "one");
        string two = FakeProject.Make(temp.Root, "two");
        Assert.Null(session.CopyPackage(package, one, selected).Problem);
        Assert.Null(session.CopyProjectContent(one, two, manuscript.Unit).Problem);
        Assert.Empty(session.LibraryContents().Items);
        foreach (string folder in new[] { one, two })
        {
            using var sources = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, "ked-sources.json")));
            var source = Assert.Single(sources.RootElement.GetProperty("credits").EnumerateArray()).GetProperty("source");
            Assert.Equal(info.Creator, source.GetProperty("creator").GetString());
            Assert.Equal(info.Terms, source.GetProperty("terms").GetString());
        }
        Assert.Null(session.StoreContent(two, manuscript.Unit).Problem);
        Assert.Equal(info, Assert.Single(session.StudioContents().Items).Source);
    }

    [Fact]
    public void 이전_패키지를_직접_열면_출처를_확인하고_다른_보관함으로도_가져온다()
    {
        var offer = Prepare();
        var directory = Path.Combine(paths.Root, "market", offer.Item.Id);
        var package = Path.Combine(directory, "content.kedpack");
        var listing = Path.Combine(directory, "listing.json");
        var metadata = File.ReadAllBytes(listing);
        var bytes = File.ReadAllBytes(package);
        File.WriteAllText(listing, "{}");
        Assert.NotNull(session.ImportPackage(package).Problem);
        Assert.Empty(session.LibraryContents().Items);
        File.WriteAllBytes(listing, metadata);
        Assert.Null(session.ImportPackage(package).Problem);
        Assert.Equal(info, Assert.Single(session.StudioContents().Items).Source);
        Assert.Equal(metadata, File.ReadAllBytes(listing));
        Assert.Equal(bytes, File.ReadAllBytes(package));

        var next = new LauncherSession(new(temp.Sub("next")), Fake.Tools(), new FolderReleaseSource(temp.Sub("source")),
            new FakeStarter(), new(0, 5, 0));
        var stored = Path.Combine(paths.LibraryDirectory, offer.Item.FileName);
        Assert.Null(next.ImportPackage(stored).Problem);
        Assert.Equal(info, Assert.Single(next.StudioContents().Items).Source);
        Assert.NotNull(next.ImportPackage(stored).Problem);
        Assert.Equal(info, Assert.Single(next.StudioContents().Items).Source);
    }

    [Fact]
    public void CollectSurvivesRemovalAndPersistsSources()
    {
        var offer = Prepare();
        Assert.Null(session.Collect(offer).Problem);
        Assert.NotNull(session.Collect(offer).Problem);
        Directory.Delete(Path.Combine(paths.Root, "market"), true);
        Assert.NotNull(session.ListLocally(offer.Item, info, confirmed: true).Problem);
        var parts = session.StudioContents().Items;
        Assert.Equal(info, Assert.Single(parts).Source);
        var package = session.InstallTemplate(TemplateFixture.Package(temp, "classic")).Package;
        var project = session.Assemble(temp.Root, "새로운 밤", parts, package).Project!;
        Assert.Equal("새로운 밤", project.Name);
        Assert.NotNull(project.Story?.Manuscript);
        var json = File.ReadAllText(Path.Combine(project.Folder, "ked-sources.json"));
        Assert.Contains(manuscript.Id, json);
        Assert.DoesNotContain(temp.Root, json);
        Assert.NotNull(session.Assemble(temp.Root, "새로운 밤", parts, package).Problem);
    }

    [Fact]
    public void StoryTitleDoesNotReplaceAttribution()
    {
        var offer = Prepare();
        Assert.Null(session.Collect(offer).Problem);
        var part = Assert.Single(session.StudioContents().Items);
        Assert.Null(session.RenameStory(part.Item, "내가 쓰는 제목").Problem);
        Assert.Equal("내가 쓰는 제목", session.StoryTitle(part));
        Assert.Equal(info, Assert.Single(session.StudioContents().Items).Source);
        Assert.Equal(part, Assert.Single(session.StudioContents().Items));
    }

    [Fact]
    public void RejectsChangedTermsOrPackage()
    {
        var offer = Prepare();
        Assert.NotNull(session.Collect(offer with { Info = info with { Terms = "변경" } }).Problem);
        var file = Path.Combine(paths.Root, "market", offer.Item.Id, "content.kedpack");
        File.WriteAllText(file, "broken");
        Assert.NotNull(session.Collect(offer).Problem);
        Assert.Single(session.MarketContents().Problems);
        Assert.Empty(Directory.GetFiles(paths.LibraryDirectory));
    }

    [Fact]
    public void DamagedAssetLeavesNoPartialProject()
    {
        string path = Path.Combine(original, "assets/audio");
        Directory.CreateDirectory(path);
        File.WriteAllText(Path.Combine(path, "rain.wav"), "rain");
        var audio = session.StoreContent(original, new("assets/audio/rain.wav")).Item!;
        var parts = session.StudioContents().Items.OrderByDescending(p => p.Item == manuscript).ToArray();
        using (var zip = System.IO.Compression.ZipFile.Open(Path.Combine(paths.LibraryDirectory, audio.FileName), System.IO.Compression.ZipArchiveMode.Update))
        using (var stream = zip.GetEntry("assets/audio/rain.wav")!.Open()) stream.WriteByte(42);
        Assert.Equal(2, session.StudioContents().Items.Count);
        var template = session.InstallTemplate(TemplateFixture.Package(temp, "classic")).Package;
        Assert.NotNull(template);
        Assert.Contains("지문", session.Assemble(temp.Root, "취소", parts, template).Problem);
        Assert.False(Directory.Exists(Path.Combine(temp.Root, "취소")));
        Assert.Empty(Directory.GetDirectories(temp.Root, ".ked-*"));
    }

    [Fact]
    public void PreviewChecksThePictureBeforeAndAfterCollection()
    {
        string folder = Path.Combine(original, "assets/backgrounds");
        Directory.CreateDirectory(folder);
        var png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=");
        File.WriteAllBytes(Path.Combine(folder, "moon.png"), png);
        var item = session.StoreContent(original, new("assets/backgrounds/moon.png")).Item!;
        Assert.Null(session.ListLocally(item, info, confirmed: true).Problem);
        Assert.Equal(png, session.PreviewPicture(item, true));
        Assert.Equal(png, session.PreviewPicture(item, false));
        File.WriteAllText(Path.Combine(paths.LibraryDirectory, item.FileName), "changed");
        Assert.Null(session.PreviewPicture(item, false));
    }

    [Fact]
    public void RejectsMissingStoryDuplicateVersionNestedOrUnsafeName()
    {
        var story = Assert.Single(session.StudioContents().Items);
        Assert.NotNull(session.Assemble(temp.Root, "empty", []).Problem);
        Assert.NotNull(session.Assemble(temp.Root, "twice", [story, story]).Problem);
        Assert.NotNull(session.Assemble(original, "nested", [story]).Problem);
        Assert.NotNull(session.Assemble(temp.Root, "../escape", [story]).Problem);
        Assert.NotNull(session.ListLocally(story.Item, info with { Creator = " " }, confirmed: true).Problem);
    }

    [Fact]
    public void LaterImportsKeepOriginalTermsWhenListingDisappears()
    {
        var offer = Prepare();
        Assert.Null(session.Collect(offer).Problem);
        Directory.Delete(Path.Combine(paths.Root, "market"), true);
        var target = FakeProject.Make(temp.Root, "later");
        Assert.Null(session.ApplyContent(target, offer.Item).Problem);
        Directory.CreateDirectory(Path.Combine(original, "assets/audio"));
        File.WriteAllText(Path.Combine(original, "assets/audio/sound.wav"), "clip");
        var audio = session.StoreContent(original, new("assets/audio/sound.wav")).Item!;
        Assert.Null(session.ApplyContent(target, audio).Problem);
        using var json = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(target, "ked-sources.json")));
        var rows = json.RootElement.GetProperty("credits");
        Assert.Equal(2, rows.GetArrayLength());
        Assert.Equal(info.Terms, rows[0].GetProperty("source").GetProperty("terms").GetString());
        Assert.Equal(audio.Id, rows[1].GetProperty("id").GetString());
    }
}
