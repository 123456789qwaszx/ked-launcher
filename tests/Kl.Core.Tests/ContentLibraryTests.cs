using System.IO.Compression;
using System.Text.Json;

namespace Kl.Core.Tests;

public sealed class ContentLibraryTests : IDisposable
{
    private readonly TempFolder _temp = new();
    private readonly LauncherPaths _paths;
    private readonly string _source;
    private readonly string _target;
    private readonly LauncherSession _session;

    public ContentLibraryTests()
    {
        _source = FakeProject.Make(_temp.Root, "source");
        _target = FakeProject.Make(_temp.Root, "target");
        _paths = new(_temp.Sub("launcher"));
        _session = Open(_paths);
    }

    private LauncherSession Open(LauncherPaths paths) => new(paths, new ToolsFile("fake", [Fake.Tool]),
        new FolderReleaseSource(_temp.Sub("releases")), new FakeStarter(), new(0, 5, 0));

    public void Dispose() => _temp.Dispose();

    private string Put(string relative, string value = "original")
    {
        string path = Path.Combine(_source, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, value);
        return path;
    }

    [Fact]
    public void R03RoundTripKeepsRelativePathsAndRejectsCollisions()
    {
        using var doc = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "r03/keys.json")));
        foreach (var row in doc.RootElement.GetProperty("valid").EnumerateArray())
        {
            string path = row[1].GetString()!;
            Put(path, row[2].GetString()!);
        }
        var actual = _session.ProjectContents(_source);
        Assert.Empty(actual.Problems);
        Assert.Equal(8, actual.Items.Count);
        string direct = FakeProject.Make(_temp.Root, "direct");
        foreach (var unit in actual.Items)
        {
            var item = _session.StoreContent(_source, unit);
            Assert.Null(item.Problem);
            Assert.Null(_session.ApplyContent(_target, item.Item!).Problem);
            Assert.Null(_session.CopyProjectContent(_source, direct, unit).Problem);
            Assert.True(LauncherSession.ContentConflict(_target, unit).Exists);
        }
        foreach (var root in new[] { direct, _target })
        {
            var files = DistributionStory.Walk(root, "assets").ToArray();
            foreach (var row in doc.RootElement.GetProperty("valid").EnumerateArray())
            {
                var path = row[1].GetString()!;
                Assert.Contains(path, files);
                Assert.Equal(row[2].GetString(), File.ReadAllText(Path.Combine(root, path)));
            }
        }
        foreach (var row in doc.RootElement.GetProperty("invalid").EnumerateArray())
        {
            var kind = Enum.Parse<Ked.AssetKeys.AssetKind>(row[0].GetString()!);
            Assert.Throws<InvalidDataException>(() => ProjectAssets.Parse(kind, row[1].GetString()!));
        }
        foreach (var row in doc.RootElement.GetProperty("collision").EnumerateArray())
        {
            string a = row[1].GetString()!, b = row[2].GetString()!;
            var problem = Assert.Throws<InvalidDataException>(() => { ProjectAssets.Index([a, b]); });
            Assert.Contains(a, problem.Message);
            Assert.Contains(b, problem.Message);
        }
        Put("assets/portraits/Mina/a/01.png");
        Assert.NotEmpty(_session.ProjectContents(_source).Problems);
        Assert.NotNull(_session.StoreContent(_source, new("assets/portraits/Mina")).Problem);
    }

    [Fact]
    public void 직접_복사는_보관함과_현재_작품을_바꾸지_않고_덮어쓰기를_막는다()
    {
        var path = Put("assets/portraits/서리/a/01.png");
        Put("assets/portraits/서리/b/02.png");
        var unit = Assert.Single(_session.ProjectContents(_source).Items);
        _session.OpenProject(_target);
        var result = _session.CopyProjectContent(_source, _target, unit);
        Assert.Null(result.Problem);
        Assert.Equal(2, result.Item!.Count);
        Assert.Equal(_target, Assert.Single(_session.RecentProjects));
        Assert.Empty(_session.LibraryContents().Items);
        Assert.Contains(result.Item.Id, File.ReadAllText(Path.Combine(_target, "ked-sources.json")));
        File.WriteAllText(path, "edited");
        Assert.NotNull(_session.CopyProjectContent(_source, _target, unit).Problem);
        Assert.Equal("original", File.ReadAllText(Path.Combine(_target, unit.Target, "a/01.png")));
        Assert.Equal("edited", File.ReadAllText(path));
    }

    [Fact]
    public void 직접_복사는_출처_파일_오류와_선택한_패키지의_변경을_거절한다()
    {
        string path = Put("assets/backgrounds/sea.png");
        var unit = Assert.Single(_session.ProjectContents(_source).Items);
        string sources = Path.Combine(_target, "ked-sources.json");
        File.WriteAllText(sources, "{");
        Assert.NotNull(_session.CopyProjectContent(_source, _target, unit).Problem);
        Assert.False(File.Exists(Path.Combine(_target, unit.Target)));
        Assert.Equal("{", File.ReadAllText(sources));
        File.Delete(sources);
        var item = _session.StoreContent(_source, unit).Item!;
        var file = Path.Combine(_paths.LibraryDirectory, item.FileName);
        var selection = LauncherSession.InspectPackage(file).Part!;
        File.WriteAllText(path, "changed");
        var other = _session.StoreContent(_source, unit).Item!;
        Assert.NotNull(_session.CopyPackage(Path.Combine(_paths.LibraryDirectory, other.FileName), _target, selection).Problem);
        Assert.False(File.Exists(Path.Combine(_target, unit.Target)));
        Assert.False(File.Exists(sources));
        if (Directory.Exists(Path.Combine(_target, ".ked"))) Assert.Empty(Directory.EnumerateDirectories(Path.Combine(_target, ".ked")));
    }

    [Fact]
    public void 다른_런처에서_원고를_받아_목차에_있는_판만_꺼낸다()
    {
        Put("story/project.vnproject.json", """{"files":[{"path":"chapters/sf_one.vnstory.json"}]}""");
        Put("story/chapters/sf_one.vnstory.json", """{"name":"새벽","nodes":[]}""");
        Put("story/story/old.vnstory.json");
        Put("story/runtime.target.json");
        Put("story/staging/compose.json");
        var unit = Assert.Single(_session.ProjectContents(_source).Items);
        var item = _session.StoreContent(_source, unit).Item!;
        Assert.Equal(2, item.Count);
        LauncherSession other = Open(new(_temp.Sub("other")));
        Assert.Equal(item, other.ImportPackage(Path.Combine(_paths.LibraryDirectory, item.FileName)).Item);
        Directory.Delete(_source, true);
        Assert.Null(other.ApplyContent(_target, item).Problem);
        var story = KedProject.Read(_target).Project!.Story!;
        Assert.NotNull(story.Manuscript);
        Assert.Equal(2, Directory.GetFiles(story.Folder, "*", SearchOption.AllDirectories).Length);
        Assert.Contains("새벽", File.ReadAllText(Path.Combine(story.Folder, "chapters/sf_one.vnstory.json")));
    }

    [Fact]
    public void 인물은_옷과_설정을_묶고_중복과_덮어쓰기를_막는다()
    {
        Put("assets/portraits/서리/character.json", "{}");
        string first = Put("assets/portraits/서리/a/01.png");
        Put("assets/portraits/서리/b/02.PNG");
        Put("assets/portraits/서리/b/draft.psd");
        var unit = Assert.Single(_session.ProjectContents(_source).Items);
        var item = _session.StoreContent(_source, unit).Item!;
        Assert.Equal(3, item.Count);
        Assert.NotNull(_session.StoreContent(_source, unit).Problem);
        File.WriteAllText(first, "later");
        var next = _session.StoreContent(_source, unit).Item!;
        Assert.NotEqual(item.Id, next.Id);
        Assert.Equal(2, Open(_paths).LibraryContents().Items.Count);
        Assert.Null(_session.ApplyContent(_target, item).Problem);
        Assert.NotNull(_session.ApplyContent(_target, next).Problem);
        Assert.Equal("original", File.ReadAllText(Path.Combine(_target, unit.Target, "a/01.png")));
        Assert.False(File.Exists(Path.Combine(_target, unit.Target, "b/draft.psd")));
        Assert.Equal("later", File.ReadAllText(first));
    }

    [Theory]
    [InlineData("assets/backgrounds/rain.png")]
    [InlineData("assets/audio/piano.wav")]
    [InlineData("assets/cutin-panels/cut.png")]
    [InlineData("assets/popups/편지.png")]
    [InlineData("assets/emojis/star.png")]
    [InlineData("motions/walk.motion-authoring.json")]
    public void 단일_파일도_독립적인_사본으로_적용한다(string path)
    {
        Put(path);
        Put("assets/audio/extra.txt");
        var unit = Assert.Single(_session.ProjectContents(_source).Items);
        var item = _session.StoreContent(_source, unit).Item!;
        Assert.Null(_session.ApplyContent(_target, item).Problem);
        Assert.Equal("original", File.ReadAllText(Path.Combine(_target, path)));
        Assert.NotNull(_session.ApplyContent(_target, item).Problem);
    }

    [Theory]
    [InlineData("../out.png")]
    [InlineData("assets/portraits/a/../../out.png")]
    [InlineData("assets/backgrounds/CON.png")]
    [InlineData("assets/backgrounds/c:other.png")]
    [InlineData("assets/backgrounds/..\\bad.png")]
    [InlineData("assets/backgrounds/.x.png")]
    [InlineData("assets/audio/bad.exe")]
    [InlineData("stories/../bad")]
    [InlineData("ked-project.json")]
    [InlineData("/outside.png")]
    public void 허용하지_않은_경로의_외부_패키지를_거절한다(string target)
    {
        string file = Path.Combine(_temp.Root, "bad.kedpack");
        using (var zip = ZipFile.Open(file, ZipArchiveMode.Create))
        {
            zip.CreateEntry(target);
            using var manifest = zip.CreateEntry("manifest.json").Open();
            JsonSerializer.Serialize(manifest, new { format = "ked-content/1", target,
                files = new[] { new { path = target, size = 0, sha256 = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData([])) } } });
        }
        Assert.NotNull(_session.ImportPackage(file).Problem);
        Assert.Empty(Directory.GetFileSystemEntries(_paths.LibraryDirectory));
    }

    [Fact]
    public void 손상된_두번째_표정은_인물_전체를_취소하고_다른_목록을_보호한다()
    {
        Put("assets/portraits/leaf/a/01.png");
        string last = "assets/portraits/leaf/a/02.png";
        Put(last);
        var unit = Assert.Single(_session.ProjectContents(_source).Items);
        var item = _session.StoreContent(_source, unit).Item!;
        string file = Path.Combine(_paths.LibraryDirectory, item.FileName);
        using (var zip = ZipFile.Open(file, ZipArchiveMode.Update))
        {
            zip.GetEntry(last)!.Delete();
            using var entry = zip.CreateEntry(last).Open();
            entry.Write("modified"u8);
        }
        File.WriteAllText(Path.Combine(_paths.LibraryDirectory, "broken.kedpack"), "bad");
        var list = _session.LibraryContents();
        Assert.Single(list.Problems);
        Assert.Single(list.Items);
        Assert.NotNull(_session.ApplyContent(_target, item).Problem);
        Assert.False(Directory.Exists(Path.Combine(_target, "assets/portraits")));
        Assert.NotNull(_session.ImportPackage(file).Problem);
    }

    [Fact]
    public void 빠진_판과_바깥_경로는_원고에_담지_않는다()
    {
        var unit = new ContentUnit("story");
        Put("story/project.vnproject.json", """{"files":[{"path":"chapters/notfound.vnstory.json"}]}""");
        Assert.NotNull(_session.StoreContent(_source, unit).Problem);
        Put("story/project.vnproject.json", """{"files":[{"path":"../other.vnstory.json"}]}""");
        Assert.NotNull(_session.StoreContent(_source, unit).Problem);
        Assert.Empty(Directory.EnumerateFileSystemEntries(_paths.LibraryDirectory));
    }

    [Fact]
    public void 목록을_연_후_파일이_바뀌어도_다른_재료를_꺼내지_않는다()
    {
        Put("assets/audio/first.wav");
        Put("assets/audio/second.wav");
        var one = _session.StoreContent(_source, new("assets/audio/first.wav")).Item!;
        var two = _session.StoreContent(_source, new("assets/audio/second.wav")).Item!;
        File.Copy(Path.Combine(_paths.LibraryDirectory, two.FileName), Path.Combine(_paths.LibraryDirectory, one.FileName), true);
        Assert.NotNull(_session.ApplyContent(_target, one).Problem);
        Assert.False(Directory.Exists(Path.Combine(_target, "assets/audio")));
    }

    [Fact]
    public void 링크와_이미_있는_게임_경로를_보호한다()
    {
        Put("story/project.vnproject.json", """{"files":[]}""");
        Directory.CreateDirectory(Path.Combine(_target, "game/script"));
        var story = _session.StoreContent(_source, new("story")).Item!;
        Assert.NotNull(_session.ApplyContent(_target, story).Problem);
        if (OperatingSystem.IsWindows()) return;
        Put("assets/audio/rain.wav");
        string outside = _temp.Sub("outside");
        Directory.CreateSymbolicLink(Path.Combine(_target, "assets"), outside);
        var audio = _session.StoreContent(_source, new("assets/audio/rain.wav")).Item!;
        Assert.NotNull(_session.ApplyContent(_target, audio).Problem);
        Assert.Empty(Directory.GetFileSystemEntries(outside));
        File.CreateSymbolicLink(Path.Combine(_source, "assets/audio/link.wav"), Path.Combine(_source, "assets/audio/rain.wav"));
        Assert.NotNull(_session.StoreContent(_source, new("assets/audio/link.wav")).Problem);
    }

    [Fact]
    public void 잘못된_본문은_창고에_등록하지_않는다()
    {
        Put("story/project.vnproject.json", """{"files":[{"path":"chapters/a.vnstory.json"}]}""");
        Put("story/chapters/a.vnstory.json", "{");
        Assert.Contains("본문 형식", _session.StoreContent(_source, new("story")).Problem);
        Assert.Empty(_session.LibraryContents().Items);
    }
}
