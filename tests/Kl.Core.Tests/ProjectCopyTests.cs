namespace Kl.Core.Tests;

public sealed partial class ProjectSessionTests
{
    [Fact]
    public void 사본은_작품_데이터와_출처를_유지하고_실행_요청과_로컬_연결을_제외한다()
    {
        using Bench bench = new();
        var session = bench.Open();
        string root = FakeProject.Make(bench.Work, "source", "처음 작품");
        FakeProject.AddStory(root, "part", staging: true, game: true);
        void Put(string name, string data)
        {
            string path = Path.Combine(root, name);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, data);
        }
        string[] keep = ["story/chapters/book.vnstory.json", "story/staging/old.retired.yarn",
            "story/casting.json", "story/exported/yarn/book.yarn", "game/script/book.yarn",
            "assets/backgrounds/key.png", "motions/card.motion-authoring.json", "art-src/cover.png", "ked-sources.json"];
        foreach (string file in keep) Put(file, "{}");
        Put("ked-player.json", """{"format":"ked-player-selection/1","template":null}""");
        string[] exclude = ["player.log", "player-request.json", "player-trace.json", "player.lock", "local.json",
            "story/file.tmp", "story/runtime.target.json", ".ked-backup-test/old.yarn",
            "player-links/runtime.json", "logs/notes", "game/old.log", ".git/config"];
        foreach (string file in exclude) Put(file, "제외");
        var source = session.OpenProject(root).Project!;
        var result = session.SaveProjectCopy(source, bench.Work, "이름 있는 사본");
        Assert.Null(result.Problem);
        var copy = result.Project!;
        Assert.Equal("이름 있는 사본", copy.Name);
        Assert.True(copy.Story!.HasStaging);
        Assert.NotEqual(source.ProjectId, copy.ProjectId);
        Assert.Equal(source.Template, copy.Template);
        Assert.False(File.Exists(Path.Combine(copy.Folder, "ked-player.json")));
        foreach (string file in keep)
            Assert.Equal(File.ReadAllBytes(Path.Combine(root, file)), File.ReadAllBytes(Path.Combine(copy.Folder, file)));
        foreach (string file in exclude)
        {
            Assert.True(File.Exists(Path.Combine(root, file)));
            Assert.False(File.Exists(Path.Combine(copy.Folder, file)));
        }
        Assert.Equal("처음 작품", session.Project()!.Project!.Name);
        Assert.Equal(root, Assert.Single(session.RecentProjects));
    }

    [Fact]
    public void 잘못된_이름과_기존_폴더와_작품_속_경로에는_사본을_만들지_않는다()
    {
        using Bench bench = new();
        var session = bench.Open();
        var project = session.OpenProject(FakeProject.Make(bench.Work)).Project!;
        string existing = Directory.CreateDirectory(Path.Combine(bench.Work, "기존")).FullName;
        File.WriteAllText(Path.Combine(existing, "유지"), "처음");
        foreach (var name in new[] { "", "  ", ".", "..", "../밖", "하위/폴더", "CON", "기존" })
            Assert.Null(session.SaveProjectCopy(project, bench.Work, name).Project);
        Assert.Null(session.SaveProjectCopy(project, project.Folder, "중첩").Project);
        Assert.False(Directory.Exists(Path.Combine(project.Folder, "중첩")));
        Assert.Equal("처음", File.ReadAllText(Path.Combine(existing, "유지")));
        Assert.Empty(Directory.GetDirectories(bench.Work, ".ked-copy-*"));
    }

    [Fact]
    public void 손상된_선택_파일과_검증되지_않은_합성본은_공개하지_않는다()
    {
        using Bench bench = new();
        var session = bench.Open();
        string root = FakeProject.Make(bench.Work);
        string story = FakeProject.AddStory(root, "scene");
        var project = session.OpenProject(root).Project!;
        string path = Path.Combine(root, KedProject.FileName);
        var bytes = File.ReadAllBytes(path);
        File.WriteAllText(path, "{}");
        Assert.Null(session.SaveProjectCopy(project, bench.Work, "미완성").Project);
        File.WriteAllBytes(path, bytes);
        File.WriteAllText(Path.Combine(story, ".ked-sync.json"), "\"old\"");
        Assert.Null(session.SaveProjectCopy(project, bench.Work, "미완성").Project);
        Assert.False(Directory.Exists(Path.Combine(bench.Work, "미완성")));
        Assert.Empty(Directory.GetDirectories(bench.Work, ".ked-copy-*"));
        Assert.Equal(root, session.Project()!.Project!.Folder);
    }

    [Theory]
    [InlineData("staging/compose.json", """{"out":"../../../../game"}""")]
    [InlineData("exported/.delivered.json", """{"files":[{"folder":"../../../../old"}]}""")]
    public void 독립_도구가_사본_밖에_쓸_수_있는_경로를_거부한다(string relative, string contents)
    {
        using Bench bench = new();
        var session = bench.Open();
        string root = FakeProject.Make(bench.Work);
        string story = FakeProject.AddStory(root, "intro");
        string target = Path.Combine(story, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        File.WriteAllText(target, contents);
        var result = session.SaveProjectCopy(session.OpenProject(root).Project!, bench.Work, "새 사본");
        Assert.Contains("작품 밖", result.Problem);
        Assert.False(Directory.Exists(Path.Combine(bench.Work, "새 사본")));
        Assert.Equal(contents, File.ReadAllText(target));
    }

    [Fact]
    public void 다른_폴더를_가리키는_링크를_따라_복사하지_않는다()
    {
        if (OperatingSystem.IsWindows()) return;
        using Bench bench = new();
        var session = bench.Open();
        string root = FakeProject.Make(bench.Work);
        var source = session.OpenProject(root).Project!;
        Directory.CreateSymbolicLink(Path.Combine(root, "assets"), bench.Work);
        Assert.Null(session.SaveProjectCopy(source, bench.Work, "미완성").Project);
        Assert.False(Directory.Exists(Path.Combine(bench.Work, "미완성")));
    }
}
