namespace Kl.Core.Tests;

public sealed class ContentImportTests : IDisposable
{
    private readonly TempFolder temp = new();
    private readonly LauncherPaths paths;
    private readonly LauncherSession session;
    private readonly Listing listing = new("바닷가", "연우", "개인 연습용");

    public ContentImportTests()
    {
        paths = new(temp.Sub("launcher"));
        session = new(paths, new ToolsFile("fake", [Fake.Tool]), new FolderReleaseSource(temp.Sub("source")), new FakeStarter(), new(0, 8, 2));
    }

    public void Dispose() => temp.Dispose();

    [Fact]
    public void StoryTitlesPersistWithoutChangingIdentity()
    {
        string file = Path.Combine(temp.Root, "여름 바다.vnproject.json");
        Assert.Equal("여름 바다", ContentImport.SuggestName(file));
        File.WriteAllText(file, """{"files":[],"name":"A"}""");
        var first = session.ImportContent(new(file, "원고", "여름 바다")).Item!;
        File.WriteAllText(file, """{"files":[],"name":"B"}""");
        var second = session.ImportContent(new(file, "원고", "겨울 바다")).Item!;
        Assert.NotEqual(first.Id, second.Id);
        var reopened = new LauncherSession(paths, new ToolsFile("fake", [Fake.Tool]),
            new FolderReleaseSource(temp.Sub("other")), new FakeStarter(), new(0, 8, 2));
        var a = reopened.StudioContents().Items.Single(p => p.Item == first);
        var b = reopened.StudioContents().Items.Single(p => p.Item == second);
        Assert.Equal("여름 바다", reopened.StoryTitle(a));
        Assert.Equal("겨울 바다", reopened.StoryTitle(b));
        Assert.NotNull(reopened.RenameStory(first, "  ").Problem);
        Assert.Null(reopened.RenameStory(first, "겨울 바다").Problem);
        Assert.Equal("겨울 바다", session.StoryTitle(a));
        Assert.Equal("겨울 바다", session.StoryTitle(b));
        var template = session.InstallTemplate(TemplateFixture.Package(temp, "classic")).Package;
        var made = session.Assemble(temp.Root, "작품", [a], template);
        Assert.Null(made.Problem);
        Assert.Contains("\"A\"", File.ReadAllText(Path.Combine(made.Project!.Folder, "story", "project.vnproject.json")));
        Assert.Empty(session.StudioContents().Problems);
    }

    [Fact]
    public void NewAssetsUseCanonicalKeys()
    {
        var image = Image();
        Assert.Equal("assets/backgrounds/school/room.png", session.ImportContent(new(image, "배경", "School/Room")).Item!.Unit.Target);
        Assert.NotNull(session.ImportContent(new(image, "인물", "Mina/a")).Problem);
    }

    private string Image()
    {
        string path = Path.Combine(temp.Root, "여름 바다.PNG");
        File.WriteAllBytes(path, Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII="));
        return path;
    }

    [Theory]
    [InlineData("배경", "backgrounds/여름_바다.png")]
    [InlineData("인물", "portraits/여름_바다/a/01.png")]
    [InlineData("컷인", "cutin-panels/여름_바다.png")]
    [InlineData("팝업", "popups/여름_바다.png")]
    [InlineData("이모지", "emojis/여름_바다.png")]
    public void 그림을_보관하고_다시_선택해_등록해도_사본은_하나다(string kind, string relative)
    {
        var path = Image();
        var source = new ContentImport(path, kind, ContentImport.SuggestName(path));
        var item = session.ImportContent(source).Item!;
        Assert.NotNull(item);
        Assert.Empty(session.MarketContents().Items);
        Assert.Null(session.ImportContent(source, listing, confirmed: true).Problem);
        Assert.NotNull(session.ImportContent(source, listing, confirmed: true).Problem);
        Assert.Single(session.LibraryContents().Items);
        Assert.Equal(listing, Assert.Single(session.MarketContents().Items).Info);
        var project = FakeProject.Make(temp.Root, "new");
        Assert.Null(session.ApplyContent(project, item).Problem);
        Assert.Equal(File.ReadAllBytes(path), File.ReadAllBytes(Path.Combine(project, "assets", relative)));
    }

    [Fact]
    public void 원고는_목차의_본문만_담고_외부_경로와_누락을_거부한다()
    {
        var path = Path.Combine(temp.Root, "draft.vnproject.json");
        var source = new ContentImport(path, "원고", ContentImport.SuggestName(path));
        Assert.Equal("draft", source.Name);
        File.WriteAllText(path, """{"files":[{"path":"../bad.vnstory.json"}]}""");
        Assert.NotNull(session.ImportContent(source, listing, confirmed: true).Problem);
        File.WriteAllText(path, """{"files":[{"path":"chapters/a.vnstory.json"}]}""");
        Assert.NotNull(session.ImportContent(source, listing, confirmed: true).Problem);
        Assert.Empty(session.MarketContents().Items);
        string folder = temp.Sub("chapters");
        File.WriteAllText(Path.Combine(folder, "a.vnstory.json"), """{"nodes":[]}""");
        File.WriteAllText(Path.Combine(folder, "unrelated.vnstory.json"), "{}");
        Assert.Null(session.ImportContent(source, listing, confirmed: true).Problem);
        Assert.Equal(2, Assert.Single(session.LibraryContents().Items).Count);
        Assert.NotNull(session.Assemble(temp.Root, "새 작품", session.StudioContents().Items, session.InstallTemplate(TemplateFixture.Package(temp, "classic")).Package).Project);
    }

    [Fact]
    public void 잘못된_형식과_이름_누락된_등록정보는_보관하지_않는다()
    {
        var image = Image();
        var source = new ContentImport(image, "배경", "sea");
        foreach (var name in new[] { "CON", " ", "../up", "한 칸", "a//b", "a.png", "a.", ".abc" })
            Assert.NotNull(session.ImportContent(source with { Name = name }).Problem);
        Assert.NotNull(session.ImportContent(source with { Kind = "소리" }).Problem);
        Assert.NotNull(session.ImportContent(source, listing with { Terms = " " }, confirmed: true).Problem);
        File.WriteAllText(image, "not png");
        Assert.NotNull(session.ImportContent(source, listing, confirmed: true).Problem);
        Assert.Empty(session.LibraryContents().Items);
        Assert.Empty(session.MarketContents().Items);
        Assert.Empty(Directory.GetFiles(paths.LibraryDirectory));
    }

    [Fact]
    public void 소리는_원본을_유지하고_받은_패키지는_파일로도_재등록하지_않는다()
    {
        string wav = Path.Combine(temp.Root, "rain.wav");
        File.WriteAllText(wav, "wrong");
        var source = new ContentImport(wav, "소리", "rain");
        Assert.NotNull(session.ImportContent(source).Problem);
        byte[] bytes = new byte[44];
        "RIFF"u8.CopyTo(bytes);
        "WAVE"u8.CopyTo(bytes.AsSpan(8));
        File.WriteAllBytes(wav, bytes);
        Assert.Null(session.ImportContent(source, listing, confirmed: true).Problem);
        var offer = Assert.Single(session.MarketContents().Items);
        File.Delete(Path.Combine(paths.LibraryDirectory, offer.Item.FileName));
        Assert.Null(session.Collect(offer).Problem);
        Directory.Delete(Path.Combine(paths.Root, "market"), true);
        Assert.NotNull(session.ImportContent(source, listing, confirmed: true).Problem);
        Assert.Empty(session.MarketContents().Items);
        Assert.Equal(bytes, File.ReadAllBytes(wav));
    }
}
