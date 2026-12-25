namespace Kl.Core.Tests;

/// <summary>프로젝트 폴더를 읽고 · 틀을 세우고 · 견본을 복사한다 — 지어낸 폴더에서.</summary>
public sealed class KedProjectTests
{
    [Fact]
    public void 빈_작품과_원고와_재생본을_독립적으로_판독한다()
    {
        using TempFolder temp = new();
        string folder = FakeProject.Make(temp.Root);
        var empty = KedProject.Read(folder).Project!;
        Assert.Null(empty.Story);
        Assert.Null(KedProject.ManuscriptProblem(empty));
        Assert.False(Directory.Exists(Path.Combine(folder, "story")));
        var story = FakeProject.AddStory(folder, "chapter", game: true);
        Directory.CreateDirectory(Path.Combine(story, "staging"));
        var written = KedProject.Read(folder).Project!;
        Assert.True(written.Story!.HasGame);
        Assert.NotNull(written.Story.Manuscript);
        Assert.False(written.Story.HasStaging);
        File.Delete(written.Story.Manuscript!);
        var playback = KedProject.Read(folder).Project!;
        Assert.Null(playback.Story!.Manuscript);
        Assert.True(playback.Story.HasGame);
        Assert.NotNull(KedProject.ManuscriptProblem(playback));
        Assert.Equal(empty.ProjectId, playback.ProjectId);
    }

    [Theory]
    [InlineData("{}", false)]
    [InlineData("""{"format":"ked-project/1"}""", false)]
    [InlineData("not-json", false)]
    [InlineData("\"distribution\":true", true)]
    [InlineData("\"name\":\"duplicate\"", true)]
    [InlineData("\"story\":\"old\"", true)]
    public void 잘못된_명세는_열지_않는다(string input, bool append)
    {
        using TempFolder temp = new();
        string folder = FakeProject.Make(temp.Root);
        string path = Path.Combine(folder, KedProject.FileName);
        string json = File.ReadAllText(path);
        File.WriteAllText(path, append ? json[..^1] + "," + input + "}" : input);
        Assert.Null(KedProject.Read(folder).Project);
    }

    [Fact]
    public void 안쪽_폴더에서_위로_올라가며_프로젝트를_찾는다()
    {
        using TempFolder temp = new();
        string project = FakeProject.Make(temp.Root);
        string story = FakeProject.AddStory(project, "tale", staging: true);

        Assert.Equal(project, KedProject.Find(project));
        Assert.Equal(project, KedProject.Find(project + Path.DirectorySeparatorChar));
        Assert.Equal(project, KedProject.Find(Path.Combine(story, "staging")));
        Assert.Null(KedProject.Find(temp.Sub("elsewhere")));
    }

    [Fact]
    public void 빈_프로젝트에_설치_경로를_남기지_않는다()
    {
        using TempFolder temp = new();
        string folder = Path.Combine(temp.Root, "빈 작품");
        Assert.Null(KedProject.Create(folder, Pin));
        var project = KedProject.Read(folder).Project!;
        Assert.Equal(Pin, project.Template);
        Assert.Equal("빈 작품", project.Name);
        Assert.Null(project.Story);
        Assert.False(File.Exists(Path.Combine(folder, "ked-player.json")));
        Assert.False(Directory.Exists(Path.Combine(folder, "story")));
    }

    private static readonly ProjectTemplate Pin = new("ked-template-classic", "1.0.0", new string('a', 64), 1, 1);

    [Fact]
    public void 이미_프로젝트이거나_프로젝트_안이거나_쓰던_폴더면_틀을_세우지_않는다()
    {
        using TempFolder temp = new();
        string project = FakeProject.Make(temp.Root);
        string before = File.ReadAllText(Path.Combine(project, KedProject.FileName));

        string used = temp.Sub("used");
        Directory.CreateDirectory(Path.Combine(used, "stories"));
        string withAssets = temp.Sub("with-assets");
        Directory.CreateDirectory(Path.Combine(withAssets, "assets"));

        Assert.Contains("이미 프로젝트다", KedProject.Create(project, Pin));
        Assert.Contains("프로젝트 안에는", KedProject.Create(Path.Combine(project, "inner"), Pin));
        Assert.Contains("stories", KedProject.Create(used, Pin));
        Assert.Contains("assets", KedProject.Create(withAssets, Pin));

        Assert.Equal(before, File.ReadAllText(Path.Combine(project, KedProject.FileName)));
        Assert.False(Directory.Exists(Path.Combine(project, "inner")));
        Assert.False(File.Exists(Path.Combine(used, KedProject.FileName)));
    }

    [Fact]
    public void 견본을_복사한다_PC마다의_파일과_임시_파일은_두고_간다()
    {
        using TempFolder temp = new();
        string source = FakeProject.Make(temp.Sub("installed"), "sample-project");
        FakeProject.AddStory(source, "tale", staging: true, game: true);
        File.WriteAllText(Path.Combine(source, "player.log"), "log");
        File.WriteAllText(Path.Combine(source, "player-request.json"), "{}");
        File.WriteAllText(Path.Combine(source, "player.lock"), string.Empty);
        File.WriteAllText(Path.Combine(source, "game", "script", "scene.yarn.tmp"), "half");
        File.WriteAllText(Path.Combine(source, ".gitignore"), "player.log\n");

        string destination = Path.Combine(temp.Sub("mine"), "sample-project");

        Assert.Null(KedProject.CopySample(source, destination));

        ProjectStory story = KedProject.Read(destination).Project!.Story!;
        Assert.True(story.HasStaging);
        Assert.True(story.HasGame);
        Assert.True(File.Exists(Path.Combine(destination, ".gitignore")));
        Assert.False(File.Exists(Path.Combine(destination, "player.log")));
        Assert.False(File.Exists(Path.Combine(destination, "player-request.json")));
        Assert.False(File.Exists(Path.Combine(destination, "player.lock")));
        Assert.Empty(Directory.GetFiles(destination, "*.tmp", SearchOption.AllDirectories));

        // 본보기는 그대로다.
        Assert.True(File.Exists(Path.Combine(source, "player.log")));
    }

    [Fact]
    public void 받을_자리가_이미_있거나_프로젝트_안이거나_견본이_없으면_복사하지_않는다()
    {
        using TempFolder temp = new();
        string source = FakeProject.Make(temp.Sub("installed"), "sample-project");
        string taken = temp.Sub("taken");
        string project = FakeProject.Make(temp.Root, "다른-작품");

        Assert.Contains("이미 있다", KedProject.CopySample(source, taken));
        Assert.Contains("프로젝트 안에는", KedProject.CopySample(source, Path.Combine(project, "sample-project")));
        Assert.Contains("견본이 없다", KedProject.CopySample(temp.Sub("nothing"), Path.Combine(temp.Root, "fresh")));

        Assert.Empty(Directory.GetFileSystemEntries(taken));
        Assert.False(Directory.Exists(Path.Combine(project, "sample-project")));
        Assert.False(Directory.Exists(Path.Combine(temp.Root, "fresh")));
    }
}
