namespace Kl.Core.Tests;

/// <summary>프로젝트 폴더를 읽고 · 틀을 세우고 · 견본을 복사한다 — 지어낸 폴더에서.</summary>
public sealed class KedProjectTests
{
    [Fact]
    public void 프로젝트의_이름과_이야기와_몸짓_저작본을_읽는다()
    {
        using TempFolder temp = new();
        string project = FakeProject.Make(temp.Root, player: "0.1");
        FakeProject.AddStory(project, "b_tale", staging: true, game: true);
        FakeProject.AddStory(project, "a_tale", manuscript: false);
        FakeProject.AddStory(project, ".hidden");
        string motions = FakeProject.AddMotions(project);

        // 원고가 둘이면 어느 것인지 모른다 — 고르지 않는다.
        string twins = FakeProject.AddStory(project, "c_twins");
        File.WriteAllText(Path.Combine(twins, "other" + KedProject.ManuscriptSuffix), "{}");

        ProjectRead read = KedProject.Read(project);

        Assert.Null(read.Problem);
        ProjectView view = read.Project!;
        Assert.Equal(project, view.Folder);
        Assert.Equal("지어낸 작품", view.Name);
        Assert.Equal("0.1", view.Player);
        Assert.Equal(new[] { "a_tale", "b_tale", "c_twins" }, view.Stories.Select(story => story.Name).ToArray());

        ProjectStory bare = view.Stories[0];
        Assert.Null(bare.Manuscript);
        Assert.False(bare.HasStaging);
        Assert.False(bare.HasGame);

        ProjectStory staged = view.Stories[1];
        Assert.Equal(Path.Combine(project, "stories", "b_tale", "b_tale.vnproject.json"), staged.Manuscript);
        Assert.Equal(Path.Combine(project, "stories", "b_tale"), staged.Folder);
        Assert.True(staged.HasStaging);
        Assert.True(staged.HasGame);

        Assert.Null(view.Stories[2].Manuscript);
        Assert.Equal(new[] { motions }, view.MotionFiles.ToArray());
    }

    [Fact]
    public void 이름을_적지_않았으면_폴더_이름이고_이야기가_없어도_프로젝트다()
    {
        using TempFolder temp = new();
        string project = FakeProject.Make(temp.Root, "빈-작품", name: null);

        ProjectView view = KedProject.Read(project).Project!;

        Assert.Equal("빈-작품", view.Name);
        Assert.Null(view.Player);
        Assert.Empty(view.Stories);
        Assert.Empty(view.MotionFiles);
    }

    [Theory]
    [InlineData(null, "ked-project.json이 없다")]
    [InlineData("{ broken", "JSON이 아니다")]
    [InlineData("[]", "JSON 객체가 아니다")]
    [InlineData("""{ "name": "x" }""", "format")]
    [InlineData("""{ "format": "other/1" }""", "format")]
    [InlineData("""{ "format": "ked-project/x" }""", "format")]
    [InlineData("""{ "format": "ked-project/2" }""", "런처를 새 판으로")]
    public void 읽을_수_없는_프로젝트는_까닭을_말한다(string? json, string expected)
    {
        using TempFolder temp = new();

        if (json is not null)
        {
            File.WriteAllText(Path.Combine(temp.Root, KedProject.FileName), json);
        }

        ProjectRead read = KedProject.Read(temp.Root);

        Assert.Null(read.Project);
        Assert.Contains(expected, read.Problem);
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
    public void 빈_프로젝트의_틀을_세운다()
    {
        using TempFolder temp = new();
        string folder = Path.Combine(temp.Root, "새-작품");

        Assert.Null(KedProject.Create(folder, "0.1"));

        ProjectView view = KedProject.Read(folder).Project!;
        Assert.Equal("새-작품", view.Name);
        Assert.Equal("0.1", view.Player);
        Assert.Empty(view.Stories);
        Assert.True(Directory.Exists(Path.Combine(folder, "stories")));
        Assert.True(Directory.Exists(Path.Combine(folder, "game")));

        // 그림 · 소리의 자리 — 플레이어가 읽는 종류 폴더 여섯을 빈 채로(소리는 플레이어 0.3부터).
        foreach (string kind in new[] { "backgrounds", "portraits", "emojis", "cutin-panels", "popups", "audio" })
        {
            Assert.Empty(Directory.EnumerateFileSystemEntries(Path.Combine(folder, "assets", kind)));
        }

        // PC마다의 파일은 올리지 않고, 툴이 쓰는 글은 LF로 묶는다 — 견본 프로젝트와 같다.
        string ignore = File.ReadAllText(Path.Combine(folder, ".gitignore"));
        Assert.Contains("player.log\n", ignore);
        Assert.Contains("player-request.json\n", ignore);
        Assert.Contains("player.lock\n", ignore);
        Assert.Contains("*.tmp\n", ignore);
        Assert.Contains("*.yarn text eol=lf\n", File.ReadAllText(Path.Combine(folder, ".gitattributes")));
        Assert.DoesNotContain("\r", File.ReadAllText(Path.Combine(folder, KedProject.FileName)));
    }

    [Fact]
    public void 맞출_플레이어를_모르면_player_칸을_적지_않는다()
    {
        using TempFolder temp = new();

        Assert.Null(KedProject.Create(temp.Root, null));

        Assert.DoesNotContain("player", File.ReadAllText(Path.Combine(temp.Root, KedProject.FileName)));
        Assert.Null(KedProject.Read(temp.Root).Project!.Player);
    }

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

        Assert.Contains("이미 프로젝트다", KedProject.Create(project, null));
        Assert.Contains("프로젝트 안에는", KedProject.Create(Path.Combine(project, "inner"), null));
        Assert.Contains("stories", KedProject.Create(used, null));
        Assert.Contains("assets", KedProject.Create(withAssets, null));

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
        File.WriteAllText(Path.Combine(source, "game", "story", "tale", "scene.yarn.tmp"), "half");
        File.WriteAllText(Path.Combine(source, ".gitignore"), "player.log\n");

        string destination = Path.Combine(temp.Sub("mine"), "sample-project");

        Assert.Null(KedProject.CopySample(source, destination));

        ProjectStory story = Assert.Single(KedProject.Read(destination).Project!.Stories);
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
