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
        Assert.Empty(Directory.EnumerateDirectories(_target, ".ked-cast-*"));
    }

    [Fact]
    public void 다른_런처에서_원고를_받아_목차에_있는_판만_꺼낸다()
    {
        Put("stories/dawn/project.vnproject.json", """{"files":[{"path":"story/sf_one.vnstory.json"}]}""");
        Put("stories/dawn/story/sf_one.vnstory.json", """{"name":"새벽","nodes":[]}""");
        Put("stories/dawn/story/old.vnstory.json");
        Put("stories/dawn/runtime.target.json");
        Put("stories/dawn/staging/compose.json");
        var unit = Assert.Single(_session.ProjectContents(_source).Items);
        var item = _session.StoreContent(_source, unit).Item!;
        Assert.Equal(2, item.Count);
        LauncherSession other = Open(new(_temp.Sub("other")));
        Assert.Equal(item, other.ImportPackage(Path.Combine(_paths.LibraryDirectory, item.FileName)).Item);
        Directory.Delete(_source, true);
        Assert.Null(other.ApplyContent(_target, item).Problem);
        var story = Assert.Single(KedProject.Read(_target).Project!.Stories);
        Assert.NotNull(story.Manuscript);
        Assert.Equal(2, Directory.GetFiles(story.Folder, "*", SearchOption.AllDirectories).Length);
        Assert.Contains("새벽", File.ReadAllText(Path.Combine(story.Folder, "story/sf_one.vnstory.json")));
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
        Assert.Empty(Directory.GetFileSystemEntries(Path.Combine(_target, "assets/portraits")));
        Assert.NotNull(_session.ImportPackage(file).Problem);
    }

    [Fact]
    public void 빠진_판과_바깥_경로는_원고에_담지_않는다()
    {
        var unit = new ContentUnit("stories/start");
        Put("stories/start/start.vnproject.json", """{"files":[{"path":"story/notfound.vnstory.json"}]}""");
        Assert.NotNull(_session.StoreContent(_source, unit).Problem);
        Put("stories/start/start.vnproject.json", """{"files":[{"path":"../other.vnstory.json"}]}""");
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
        Assert.Empty(Directory.EnumerateFileSystemEntries(Path.Combine(_target, "assets/audio")));
    }

    [Fact]
    public void 링크와_이미_있는_게임_경로를_보호한다()
    {
        Put("stories/night/story.vnproject.json", """{"files":[]}""");
        Directory.CreateDirectory(Path.Combine(_target, "game/story/night"));
        var story = _session.StoreContent(_source, new("stories/night")).Item!;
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
        Put("stories/dawn/project.vnproject.json", """{"files":[{"path":"story/a.vnstory.json"}]}""");
        Put("stories/dawn/story/a.vnstory.json", "{");
        Assert.Contains("본문 형식", _session.StoreContent(_source, new("stories/dawn")).Problem);
        Assert.Empty(_session.LibraryContents().Items);
    }
}
