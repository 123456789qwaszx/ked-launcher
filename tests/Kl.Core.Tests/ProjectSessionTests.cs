namespace Kl.Core.Tests;

/// <summary>
/// 화면이 부르는 프로젝트의 길 — 열기 · 기억하기 · 「재생」 · 툴을 열 것과 함께 열기 · 견본 받기 · 새 프로젝트.
/// 릴리스와 프로젝트는 지어낸 폴더, 프로세스는 가짜다.
/// </summary>
public sealed class ProjectSessionTests
{
    private const string Writer = "ked-fake-writer";
    private const string Stager = "ked-fake-stager";
    private const string Rigger = "ked-fake-rigger";
    private const string Player = "ked-fake-player";

    [Fact]
    public void 연_프로젝트를_기억하고_폴더에서_다시_읽는다()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work);
        string story = FakeProject.AddStory(project, "tale");
        LauncherSession session = bench.Open();

        Assert.Null(session.Project());
        Assert.Empty(session.RecentProjects);

        // 이야기 폴더를 골라도 그 프로젝트가 열린다.
        ProjectRead opened = session.OpenProject(story);

        Assert.Equal(project, opened.Project!.Folder);
        Assert.Equal(new[] { project }, session.RecentProjects.ToArray());
        Assert.Equal("tale", Assert.Single(session.Project()!.Project!.Stories).Name);

        // 진실은 폴더다 — 이야기를 더하면 다음에 읽을 때 따라온다.
        FakeProject.AddStory(project, "second");
        Assert.Equal(2, session.Project()!.Project!.Stories.Count);

        // 다시 켜도 마지막 프로젝트가 보인다.
        Assert.Equal(project, bench.Open().Project()!.Project!.Folder);
    }

    [Fact]
    public void 프로젝트가_아닌_폴더는_기억하지_않고_까닭을_말한다()
    {
        using Bench bench = new();
        LauncherSession session = bench.Open();

        ProjectRead read = session.OpenProject(bench.Work);

        Assert.Null(read.Project);
        Assert.Contains("프로젝트가 아니다", read.Problem);
        Assert.Empty(session.RecentProjects);
        Assert.Null(session.Project());
    }

    [Fact]
    public void 마지막에_연_프로젝트가_맨_앞이고_잊을_수_있다_사라진_폴더는_까닭이_보인다()
    {
        using Bench bench = new();
        string first = FakeProject.Make(bench.Work, "첫째");
        string second = FakeProject.Make(bench.Work, "둘째");
        LauncherSession session = bench.Open();

        session.OpenProject(first);
        session.OpenProject(second);
        Assert.Equal(new[] { second, first }, session.RecentProjects.ToArray());

        session.OpenProject(first);
        Assert.Equal(new[] { first, second }, session.RecentProjects.ToArray());

        Directory.Delete(first, recursive: true);
        ProjectRead gone = session.Project()!;
        Assert.Null(gone.Project);
        Assert.Contains("프로젝트가 아니다", gone.Problem);

        session.ForgetProject(first);
        Assert.Equal(new[] { second }, session.RecentProjects.ToArray());
        Assert.Equal(second, session.Project()!.Project!.Folder);
        Assert.True(Directory.Exists(second));
    }

    [Fact]
    public async Task 재생은_깐_플레이어를_그_프로젝트와_이야기로_켠다()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work);
        FakeProject.AddStory(project, "tale", game: true);
        LauncherSession session = bench.Open();
        session.OpenProject(project);

        // 플레이어가 없다 — 깔지도 않았고 자리도 모른다.
        PlayResult none = session.Play("tale");
        Assert.Equal(PlayOutcome.NoPlayer, none.Outcome);

        await bench.InstallAsync(session, Player);
        PlayResult started = session.Play("tale");

        Assert.Equal(PlayOutcome.Started, started.Outcome);
        Assert.Equal(Path.Combine(bench.Paths.VersionDirectory(Player, new ToolVersion(0, 1, 0)), Fake.Run), Assert.Single(bench.Starter.Started).File);
        Assert.Equal(new[] { "--project", project, "--story", "tale" }, Assert.Single(bench.Starter.Arguments).ToArray());
    }

    [Fact]
    public void 런처로_깔지_않은_플레이어는_PC의_자리_파일에서_찾는다()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work);
        LauncherSession session = bench.Open();
        session.OpenProject(project);

        string built = Path.Combine(bench.Work, "built", "KedPlayer.exe");
        Directory.CreateDirectory(Path.GetDirectoryName(built)!);
        File.WriteAllText(built, "x");
        bench.Locations.Write(LauncherSession.PlayerLocationName, built);

        Assert.Equal(PlayOutcome.Started, session.Play("tale").Outcome);
        Assert.Equal(built, Assert.Single(bench.Starter.Started).File);
    }

    [Fact]
    public void 연_프로젝트가_없으면_재생하지_않는다()
    {
        using Bench bench = new();

        PlayResult result = bench.Open().Play("tale");

        Assert.False(result.Ok);
        Assert.Empty(bench.Starter.Started);
    }

    [Fact]
    public async Task 일을_맡은_툴을_열_것의_경로와_함께_연다()
    {
        using Bench bench = new();
        LauncherSession session = bench.Open();
        string manuscript = Path.Combine(bench.Work, "tale.vnproject.json");

        RunResult missing = session.OpenWith(ToolsFile.WriterRole, manuscript);
        Assert.False(missing.Ok);
        Assert.Contains("깔려 있지 않다", missing.Reason);
        Assert.Equal(Writer, session.ToolTitle(ToolsFile.WriterRole));

        await bench.InstallAsync(session, Writer, name: "Fake Writer");
        RunResult opened = session.OpenWith(ToolsFile.WriterRole, manuscript);

        Assert.True(opened.Ok);
        Assert.Equal("Fake Writer", session.ToolTitle(ToolsFile.WriterRole));
        Assert.EndsWith(Path.Combine(Writer, "0.1.0", Fake.Run), Assert.Single(bench.Starter.Started).File);
        Assert.Equal(new[] { manuscript }, Assert.Single(bench.Starter.Arguments).ToArray());

        // 카드의 「실행」은 지금처럼 인자가 없다.
        session.Run(Writer);
        Assert.Empty(bench.Starter.Arguments[1]);
    }

    [Fact]
    public void 맡은_툴이_적혀_있지_않은_일은_까닭을_말한다()
    {
        using Bench bench = new();
        LauncherSession session = bench.Open(roles: false);

        RunResult result = session.OpenWith(ToolsFile.StagerRole, bench.Work);

        Assert.False(result.Ok);
        Assert.Contains("tools.json", result.Reason);
        Assert.Null(session.ToolTitle(ToolsFile.StagerRole));
        Assert.Null(session.InstalledPlayer);
    }

    [Fact]
    public async Task 견본은_깐_플레이어_곁의_것을_고른_폴더_안에_받고_연다()
    {
        using Bench bench = new();
        LauncherSession session = bench.Open();
        string mine = Path.Combine(bench.Work, "mine");
        Directory.CreateDirectory(mine);

        ProjectRead early = session.TakeSample(mine);
        Assert.Null(early.Project);
        Assert.Contains("플레이어를 먼저 받는다", early.Problem);

        await bench.InstallAsync(session, Player);
        string bundled = FakeProject.Make(bench.Paths.VersionDirectory(Player, new ToolVersion(0, 1, 0)), LauncherSession.SampleFolderName, "견본 작품", player: "0.1");
        FakeProject.AddStory(bundled, "dune_bazaar", staging: true, game: true);

        ProjectRead taken = session.TakeSample(mine);

        string copy = Path.Combine(mine, LauncherSession.SampleFolderName);
        Assert.Equal(copy, taken.Project!.Folder);
        Assert.Equal("견본 작품", taken.Project.Name);
        Assert.Equal("dune_bazaar", Assert.Single(taken.Project.Stories).Name);
        Assert.Equal(copy, session.RecentProjects[0]);
        Assert.True(session.MatchPlayer(taken.Project)!.Ok);

        // 한 번 더 받으면 덮지 않는다.
        ProjectRead again = session.TakeSample(mine);
        Assert.Null(again.Project);
        Assert.Contains("이미 있다", again.Problem);
    }

    [Fact]
    public async Task 새_프로젝트는_깐_플레이어의_판을_적는다()
    {
        using Bench bench = new();
        LauncherSession session = bench.Open();

        ProjectRead bare = session.NewProject(Path.Combine(bench.Work, "첫-작품"));
        Assert.Null(bare.Project!.Player);
        Assert.Null(session.MatchPlayer(bare.Project));

        await bench.InstallAsync(session, Player, version: "0.3.2");
        ProjectRead made = session.NewProject(Path.Combine(bench.Work, "둘째-작품"));

        Assert.Equal("둘째-작품", made.Project!.Name);
        Assert.Equal("0.3", made.Project.Player);
        Assert.Equal(made.Project.Folder, session.RecentProjects[0]);

        ProjectRead refused = session.NewProject(made.Project.Folder);
        Assert.Null(refused.Project);
        Assert.Contains("이미 프로젝트다", refused.Problem);
    }

    [Theory]
    [InlineData("0.1", "0.1.0", true, "맞음")]
    [InlineData("0.1", "0.1.7", true, "맞음")]
    [InlineData("0.1", "0.2.0", true, "맞음")]
    [InlineData("0.1", "1.0.0", true, "맞음")]
    [InlineData("0.2", "0.1.9", false, "새 판이 필요함")]
    [InlineData("1.0", "0.9.0", false, "새 판이 필요함")]
    [InlineData("0.2.1", "0.2.0", true, "맞음")]
    [InlineData("0.1", null, false, "깔려 있지 않다")]
    [InlineData("새것", "0.1.0", false, "읽지 못했다")]
    public void 프로젝트가_맞춘_플레이어와_깐_플레이어를_주_부_번호로_견준다(string wanted, string? installed, bool ok, string expected)
    {
        ToolVersion? version = ToolVersion.TryParse(installed, out ToolVersion parsed) ? parsed : null;

        PlayerMatch match = PlayerMatch.Of(wanted, version);

        Assert.Equal(ok, match.Ok);
        Assert.Contains(expected, match.Line);
        Assert.Equal("0.3", PlayerMatch.Short(new ToolVersion(0, 3, 9)));
    }

    private sealed class Bench : IDisposable
    {
        private readonly TempFolder _temp = new();

        public Bench()
        {
            Source = _temp.Sub("source");
            Work = _temp.Sub("work");
            Paths = new LauncherPaths(_temp.Sub("launcher"));
            Locations = new ProgramLocations(Path.Combine(_temp.Root, "programs"));
        }

        public string Source { get; }

        /// <summary>프로젝트를 두는 곳 — 런처 폴더 밖.</summary>
        public string Work { get; }

        public LauncherPaths Paths { get; }

        public ProgramLocations Locations { get; }

        public FakeStarter Starter { get; } = new();

        public LauncherSession Open(bool roles = true)
        {
            ToolsFile tools = new(
                "fake-owner",
                [Writer, Stager, Rigger, Player],
                Roles: roles
                    ? new Dictionary<string, string>
                    {
                        [ToolsFile.WriterRole] = Writer,
                        [ToolsFile.StagerRole] = Stager,
                        [ToolsFile.RiggerRole] = Rigger,
                        [ToolsFile.PlayerRole] = Player,
                    }
                    : null);

            return new LauncherSession(Paths, tools, new FolderReleaseSource(Source), Starter, new ToolVersion(0, 2, 0), locations: Locations);
        }

        /// <summary>지어낸 릴리스를 내고 깐다.</summary>
        public async Task InstallAsync(LauncherSession session, string tool, string version = "0.1.0", string name = "Fake Tool")
        {
            Fake.Release(Source, tool, version, name: name, commit: null);
            await session.RefreshAsync(CancellationToken.None);
            Assert.True((await session.InstallAsync(tool, null, CancellationToken.None)).Ok);
        }

        public void Dispose() => _temp.Dispose();
    }
}
