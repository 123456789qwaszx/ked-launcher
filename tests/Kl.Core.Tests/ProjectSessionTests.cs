namespace Kl.Core.Tests;

/// <summary>
/// 화면이 부르는 프로젝트의 길 — 열기 · 기억하기 · 「재생」 · 툴을 열 것과 함께 열기 · 견본 열기 · 새 견본 받기 · 새 프로젝트.
/// 릴리스와 프로젝트는 지어낸 폴더, 프로세스는 가짜다.
/// </summary>
public sealed partial class ProjectSessionTests
{
    private const string Writer = "ked-fake-writer";
    private const string Stager = "ked-fake-stager";
    private const string Rigger = "ked-fake-rigger";
    private const string Player = "ked-fake-player";

    [Fact]
    public void 고정한_작품은_최근_스무_개와_별개이며_현재_작품을_바꾸지_않는다()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work);
        FakeProject.AddStory(project, "chapter");
        LauncherSession session = bench.Open();
        session.OpenProject(project);
        session.PinProject(project, true);
        for (int i = 0; i < LauncherState.MaxProjects; i++)
        {
            session.OpenProject(FakeProject.Make(bench.Work, $"project{i}"));
        }
        LauncherSession next = bench.Open();
        Assert.Equal(21, next.RecentProjects.Count);
        Assert.Equal("project19", Path.GetFileName(next.Project()!.Project!.Folder));
        ProjectRow first = next.ProjectRows()[0];
        Assert.True(first.IsPinned);
        Assert.NotNull(first.Binding);
        Assert.False(first.Matches("CHAP"));
        Assert.True(first.Matches("classic"));
        string moved = Path.Combine(bench.Work, "moved");
        Directory.Move(project, moved);
        next.RelocateProject(project, moved);
        Assert.True(next.ProjectRows()[0].IsPinned);
        Assert.Equal(first.Binding, next.ProjectRows()[0].Binding);
        next.ForgetProject(moved);
        next.OpenProject(moved);
        Assert.False(next.ProjectRows()[0].IsPinned);
        Assert.Equal(first.Binding, next.ProjectRows()[0].Binding);
    }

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
        Assert.Equal(story, session.Project()!.Project!.Story!.Folder);
        File.Delete(Path.Combine(story, KedProject.ManuscriptFile));
        Assert.Null(session.Project()!.Project!.Story!.Manuscript);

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
        Assert.NotNull(gone.Problem);

        session.ForgetProject(first);
        Assert.Equal(new[] { second }, session.RecentProjects.ToArray());
        Assert.Equal(second, session.Project()!.Project!.Folder);
        Assert.True(Directory.Exists(second));
    }

    [Fact]
    public void 목록의_줄은_기억하는_차례로_이름과_까닭을_말한다()
    {
        using Bench bench = new();
        string first = FakeProject.Make(bench.Work, "첫째", "첫 작품", player: "0.1");
        string second = FakeProject.Make(bench.Work, "둘째", name: null);
        string gone = FakeProject.Make(bench.Work, "셋째");
        LauncherSession session = bench.Open();
        session.OpenProject(gone);
        session.OpenProject(second);
        session.OpenProject(first);
        Directory.Delete(gone, recursive: true);

        IReadOnlyList<ProjectRow> rows = session.ProjectRows();

        Assert.Equal(new[] { first, second, gone }, rows.Select(row => row.Folder).ToArray());
        Assert.Equal(new[] { "첫 작품", "둘째", "셋째" }, rows.Select(row => row.Name).ToArray());

        Assert.True(rows[0].CanOpen);
        Assert.All(rows.Take(2), row => Assert.Equal("ked-template-classic", row.Binding!.TemplateId));
        Assert.False(rows[2].CanOpen);
        Assert.Equal("폴더가 없다", rows[2].Problem);
        Assert.All(rows, row => Assert.False(row.IsSample));
    }

    [Fact]
    public void 연_때를_적고_다시_켜도_읽으며_다시_찾기는_옛_자리를_뺀다()
    {
        using Bench bench = new();
        DateTimeOffset now = new(2026, 12, 11, 21, 40, 0, TimeSpan.FromHours(9));
        string first = FakeProject.Make(bench.Work, "첫째");
        string moved = Path.Combine(bench.Work, "옮김");
        LauncherSession session = bench.Open(clock: () => now);
        session.OpenProject(first);

        // 다시 켜도 연 때가 남아 있다.
        ProjectRow row = Assert.Single(bench.Open(clock: () => now.AddDays(1)).ProjectRows());
        Assert.Equal(now, row.Opened);

        // 폴더를 옮겼다 — 줄은 "폴더가 없다"가 되고, 「다시 찾기…」로 새 자리를 고르면 옛 자리는 빠진다.
        Directory.Move(first, moved);
        Assert.True(Assert.Single(session.ProjectRows()).IsMissing);

        ProjectRead wrong = session.RelocateProject(first, bench.Work);
        Assert.Null(wrong.Project);
        Assert.Equal(new[] { first }, session.RecentProjects.ToArray());

        ProjectRead found = session.RelocateProject(first, moved);
        Assert.Equal(moved, found.Project!.Folder);
        Assert.Equal(new[] { moved }, session.RecentProjects.ToArray());
    }

    [Fact]
    public void 프로젝트는_스물까지_기억하고_넘치면_오래된_것부터_잊는다()
    {
        using Bench bench = new();
        LauncherSession session = bench.Open();
        List<string> projects = [];

        for (int i = 0; i < LauncherState.MaxProjects + 2; i++)
        {
            string project = FakeProject.Make(bench.Work, $"작품-{i:00}");
            projects.Add(project);
            session.OpenProject(project);
        }

        Assert.Equal(20, LauncherState.MaxProjects);
        Assert.Equal(20, session.RecentProjects.Count);
        Assert.Equal(projects[^1], session.RecentProjects[0]);
        Assert.DoesNotContain(projects[0], session.RecentProjects);
        Assert.DoesNotContain(projects[1], session.RecentProjects);
        Assert.Equal(20, bench.Open().RecentProjects.Count);
    }

    [Theory]
    [InlineData("2026-12-11T21:40:00+09:00", "오늘 21:40")]
    [InlineData("2026-12-11T00:05:00+09:00", "오늘 00:05")]
    [InlineData("2026-12-10T23:59:00+09:00", "어제")]
    [InlineData("2026-12-09T08:00:00+09:00", "12월 9일")]
    [InlineData("2025-12-31T08:00:00+09:00", "2025년 12월 31일")]
    [InlineData("2026-12-10T16:00:00+00:00", "오늘 01:00")]   // 다른 시간대에서 적은 것도 지금의 시간대로 본다
    public void 마지막으로_연_때를_사람의_말로(string opened, string expected)
    {
        DateTimeOffset now = new(2026, 12, 11, 22, 0, 0, TimeSpan.FromHours(9));

        Assert.Equal(expected, ProjectRow.When(DateTimeOffset.Parse(opened, System.Globalization.CultureInfo.InvariantCulture), now));
        Assert.Equal("—", ProjectRow.When(null, now));
    }

    [Fact]
    public void 찾기는_이름이나_자리에_든_글로_거른다()
    {
        ProjectRow row = new(@"C:\작업\Moon-Market", "달 시장", null, null, null, false, null);

        Assert.True(row.Matches(null));
        Assert.True(row.Matches("  "));
        Assert.True(row.Matches("달"));
        Assert.True(row.Matches("moon"));
        Assert.True(row.Matches(" 작업 "));
        Assert.False(row.Matches("모래"));
    }

    [Theory]
    [InlineData(@"C:\Users\river\Documents\작품", 64, @"C:\Users\river\Documents\작품")]
    [InlineData(@"C:\Users\river\Documents\GitHub\ked-launcher\samples\sample-project", 44, @"C:\…\ked-launcher\samples\sample-project")]
    [InlineData(@"C:\Users\river\Documents\GitHub\ked-launcher\samples\sample-project", 30, @"C:\…\samples\sample-project")]
    [InlineData("/tmp/kl-tests/0123456789abcdef/launcher/samples/sample-project", 40, "/tmp/…/launcher/samples/sample-project")]
    [InlineData(@"C:\아주-긴-이름의-폴더-하나뿐이라-줄일-곳이-없다", 16, "…-하나뿐이라-줄일-곳이-없다")]
    public void 자리는_가운데를_줄인다(string path, int max, string expected)
    {
        string shortened = ProjectRow.ShortPath(path, max);

        Assert.True(shortened.Length <= max);
        Assert.EndsWith(expected.TrimStart('…'), shortened);
        Assert.Equal(expected, shortened);
    }

    [Fact]
    public void 작품을_전환해도_원고_선택을_기록하지_않는다()
    {
        using Bench bench = new();
        var session = bench.Open();
        string a = FakeProject.Make(bench.Work, "a");
        string b = FakeProject.Make(bench.Work, "b");
        FakeProject.AddStory(a, "first", game: true);
        FakeProject.AddStory(b, "second");
        session.OpenProject(a);
        var first = session.Workbench()!;
        session.OpenProject(b);
        Assert.False(session.OpenTool(ToolsFile.WriterRole, expected: first).Ok);
        Assert.Equal(Path.Combine(b, "story", "project.vnproject.json"), session.Workbench()!.Current!.Manuscript);
        Assert.False(session.Play("first", a).Ok);
        Assert.Empty(bench.Starter.Started);
        string state = File.ReadAllText(bench.Paths.StateFile);
        Assert.DoesNotContain("selectedStory", state);
        Assert.DoesNotContain("\"played\"", state);
    }

    [Fact]
    public async Task 원고_선택_도중_파일이_사라지거나_바뀌면_다른_파일을_열지_않는다()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work);
        string story = FakeProject.AddStory(project, "first");
        string more = Path.Combine(story, "extra.vnproject.json");
        LauncherSession session = bench.Open();
        await bench.InstallAsync(session, Writer);
        await bench.InstallAsync(session, Stager);
        session.OpenProject(project);
        WorkbenchView initial = session.Workbench()!;
        File.WriteAllText(more, "{}");
        WorkbenchView menu = session.Workbench()!;
        Assert.Equal(initial.Current!.Manuscript, menu.Current!.Manuscript);
        Assert.False(session.OpenTool(ToolsFile.WriterRole, Path.Combine(project, "other.vnproject.json"), menu).Ok);
        File.Delete(more);
        Assert.False(session.OpenTool(ToolsFile.WriterRole, more, menu).Ok);
        File.Delete(initial.Current!.Manuscript!);
        Assert.False(session.OpenTool(ToolsFile.WriterRole, expected: initial).Ok);
        Assert.Null(session.Workbench()!.Current!.Manuscript);
        string folder = Directory.CreateDirectory(Path.Combine(story, "exported", "yarn")).FullName;
        Assert.False(session.OpenTool(ToolsFile.StagerRole).Ok);
        Assert.Empty(bench.Starter.Started);
        File.WriteAllText(Path.Combine(folder, "scene.yarn"), "title: Start");
        Assert.True(session.OpenTool(ToolsFile.StagerRole).Ok);
        Assert.Equal(Path.Combine(story, "staging"), Assert.Single(bench.Starter.Arguments[0]));
    }

    [Fact]
    public void 툴_줄이_넘기는_것은_명세_6_2_그대로다()
    {
        using TempFolder temp = new();
        var folder = FakeProject.Make(temp.Root);
        FakeProject.AddStory(folder, "draft", staging: true);
        var full = KedProject.Read(folder).Project!;
        Assert.Equal(Path.Combine(folder, "story", "project.vnproject.json"), WorkbenchView.Target(ToolsFile.WriterRole, full, full.Story).Path);
        Assert.Equal(Path.Combine(folder, "story", "staging"), WorkbenchView.Target(ToolsFile.StagerRole, full, full.Story).Path);
        Assert.Equal(folder, WorkbenchView.Target(ToolsFile.AssetsRole, full, full.Story).Path);
    }

    [Fact]
    public async Task 공용_Player를_고정한_템플릿_대신_사용하지_않는다()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work);
        FakeProject.AddStory(project, "tale", game: true);
        LauncherSession session = bench.Open();
        session.OpenProject(project);

        Assert.False(session.Play("story").Ok);
        await bench.InstallAsync(session, Player);
        Assert.False(session.Play("story").Ok);
        Assert.Empty(bench.Starter.Started);
    }

    [Fact]
    public void 외부_Player로_고정한_템플릿을_대신하지_않는다()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work);
        LauncherSession session = bench.Open();
        session.OpenProject(project);

        FakeProject.AddStory(project, "tale", game: true);
        string built = Path.Combine(bench.Work, "built", "KedPlayer.exe");
        Directory.CreateDirectory(Path.GetDirectoryName(built)!);
        File.WriteAllText(built, "x");
        bench.Locations.Write(LauncherSession.PlayerLocationName, built);
        Assert.False(session.Play("story").Ok);
        Assert.Empty(bench.Starter.Started);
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
        Assert.Contains("도구 관리에서 해당 도구를 먼저 설치하세요.", missing.Reason);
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

    private static void MarkBundle(LauncherPaths paths)
    {
        string studio = Directory.CreateDirectory(Path.Combine(paths.Root, "studio")).FullName;
        File.WriteAllText(Path.Combine(studio, "first-sample"), "");
        File.WriteAllText(Path.Combine(studio, "offline"), "games");
    }

    [Fact]
    public async Task Player와_이전_묶음_표식만으로_첫_견본을_실행하지_않는다()
    {
        using Bench bench = new();
        await bench.InstallAsync(bench.Open(), Player);
        Bundle(bench, "0.1.0", "chapter");
        File.Delete(bench.Paths.StateFile);
        MarkBundle(bench.Paths);
        var session = bench.Open();
        Assert.True(session.HasPlayerSample);
        Assert.Equal(StartAction.NewProject, session.BeginStartup(manage: false).Action);
        Assert.Null(session.Project());
        Assert.False(Directory.Exists(bench.Paths.SampleProject));
        Assert.Empty(bench.Starter.Started);
    }

    [Theory]
    [InlineData("")]
    [InlineData("missing")]
    [InlineData("no_game")]
    [InlineData("../playable")]
    public async Task 견본은_외부에_남은_시작_이야기_기록을_사용하지_않는다(string start)
    {
        using Bench bench = new();
        var session = bench.Open();
        await bench.InstallAsync(session, Player);
        Bundle(bench, "0.1.0", "playable", "selected");
        string player = bench.Paths.VersionDirectory(Player, new(0, 1, 0));
        FakeProject.AddStory(Path.Combine(player, LauncherSession.SampleFolderName), "no_game");
        string marker = Path.Combine(player, "sample-start.txt");
        File.WriteAllText(marker, start);
        string copy = session.OpenSample().Project!.Folder;
        string draft = Path.Combine(copy, "draft.txt");
        File.WriteAllText(draft, "edit");
        Assert.Equal("story", session.Workbench()!.Current!.Name);
        Assert.Equal(copy, session.OpenSample().Project!.Folder);
        Assert.Equal("edit", File.ReadAllText(draft));
        Assert.Empty(bench.Starter.Started);
    }

    [Fact]
    public async Task 설치_원본은_폴더_열기와_이전_상태_복원으로도_편집하지_않는다()
    {
        using Bench bench = new();
        var session = bench.Open();
        await bench.InstallAsync(session, Player);
        Bundle(bench, "0.1.0", "intro");
        string source = Path.Combine(bench.Paths.VersionDirectory(Player, new(0, 1, 0)), LauncherSession.SampleFolderName);
        Assert.Contains("설치 원본", session.OpenProject(Path.Combine(source, "stories", "intro")).Problem);
        Assert.Empty(session.RecentProjects);
        LauncherState.Load(bench.Paths.StateFile).TouchProject(source, DateTimeOffset.Now);
        var restored = bench.Open();
        Assert.Null(restored.Workbench());
        Assert.Contains("설치 원본", restored.Project()!.Problem);
        Assert.Equal(bench.Paths.SampleProject, restored.OpenSample().Project!.Folder);
    }

    [Fact]
    public async Task 작업_사본_자리가_설치_원본으로_연결되면_열거나_옮기지_않는다()
    {
        if (OperatingSystem.IsWindows()) return;
        using Bench bench = new();
        var session = bench.Open();
        await bench.InstallAsync(session, Player);
        Bundle(bench, "0.1.0", "intro");
        string source = Path.Combine(bench.Paths.VersionDirectory(Player, new(0, 1, 0)), LauncherSession.SampleFolderName);
        Directory.CreateDirectory(bench.Paths.SamplesDirectory);
        Directory.CreateSymbolicLink(bench.Paths.SampleProject, source);
        Assert.Contains("링크", session.OpenSample().Problem);
        Assert.Contains("링크", session.RenewSample().Problem);
        Assert.Empty(session.RecentProjects);
        Assert.Equal(source, new DirectoryInfo(bench.Paths.SampleProject).LinkTarget);
        Assert.True(File.Exists(Path.Combine(source, KedProject.FileName)));
    }

    [Fact]
    public async Task 견본_재개는_작업_선택을_지키고_갱신은_새_판의_시작_이야기를_고른다()
    {
        using Bench bench = new();
        var session = bench.Open();
        await bench.InstallAsync(session, Player);
        Bundle(bench, "0.1.0", "another", "intro");
        File.WriteAllText(Path.Combine(bench.Paths.VersionDirectory(Player, new(0, 1, 0)), "sample-start.txt"), "intro");
        string folder = session.OpenSample().Project!.Folder;
        Assert.Equal(folder, session.Workbench()!.Project.Folder);
        await bench.InstallAsync(session, Player, version: "0.2.0");
        Bundle(bench, "0.2.0", "another", "new_start");
        File.WriteAllText(Path.Combine(bench.Paths.VersionDirectory(Player, new(0, 2, 0)), "sample-start.txt"), "new_start");
        session = bench.Open();
        Assert.NotNull(session.OpenSample().Project);
        Assert.Contains("0.1.0", session.SampleSourcePath);
        Assert.Equal("story", session.Workbench()!.Current!.Name);
        Assert.NotNull(session.RenewSample().Kept);
        Assert.Contains("0.2.0", session.SampleSourcePath);
        Assert.Equal("story", bench.Open().Workbench()!.Current!.Name);
    }

    [Fact]
    public async Task 견본을_빠뜨린_Player_업데이트는_이전_판을_유지한다()
    {
        using Bench bench = new();
        var session = bench.Open();
        await bench.InstallAsync(session, Player);
        Bundle(bench, "0.1.0", "chapter");
        MarkBundle(bench.Paths);
        Fake.Release(bench.Source, Player, "0.2.0");
        await session.RefreshAsync(CancellationToken.None);
        var result = await session.InstallAsync(Player, null, CancellationToken.None);
        Assert.Equal(InstallOutcome.Failed, result.Outcome);
        Assert.Contains(KedProject.FileName, result.Reason);
        Assert.Equal(new ToolVersion(0, 1, 0), bench.Open().InstalledPlayer);
        Assert.False(Directory.Exists(bench.Paths.VersionDirectory(Player, new(0, 2, 0))));
        Assert.NotNull(session.OpenSample().Project);
    }

    [Fact]
    public async Task 견본은_런처_폴더의_한_자리에_받고_다음부터는_그것을_연다()
    {
        using Bench bench = new();
        LauncherSession session = bench.Open();

        ProjectRead early = session.OpenSample();
        Assert.Null(early.Project);
        Assert.Contains("도구 관리에서 Player를 먼저 설치하세요.", early.Problem);

        await bench.InstallAsync(session, Player);
        Bundle(bench, "0.1.0", "dune_bazaar");

        ProjectRead taken = session.OpenSample();

        string copy = bench.Paths.SampleProject;
        Assert.Equal(Path.Combine(bench.Paths.Root, "samples", "sample-project"), copy);
        Assert.Equal(copy, taken.Project!.Folder);
        Assert.Equal("견본 작품", taken.Project.Name);
        Assert.NotNull(taken.Project.Story);
        Assert.Equal(copy, session.RecentProjects[0]);
        Assert.True(session.IsSample(copy));
        Assert.Equal("0.1.0", File.ReadAllText(bench.Paths.SampleOriginFile).Trim());

        // 같은 판의 견본이다 — 새로 받을 것이 없다.
        Assert.Null(session.NewerSample(taken.Project));

        // 다시 열면 고친 견본이 그대로 열린다 — 덮지 않는다.
        File.WriteAllText(Path.Combine(copy, "고친-것.txt"), "내가 고쳤다");
        ProjectRead again = session.OpenSample();
        Assert.Equal(copy, again.Project!.Folder);
        Assert.True(File.Exists(Path.Combine(copy, "고친-것.txt")));
    }

    [Fact]
    public async Task 플레이어가_새_판이면_새_견본을_받고_옛것은_이름만_바꿔_남긴다()
    {
        using Bench bench = new();
        LauncherSession session = bench.Open(clock: () => new DateTimeOffset(2026, 12, 11, 16, 43, 0, TimeSpan.FromHours(9)));
        await bench.InstallAsync(session, Player);
        Bundle(bench, "0.1.0", "dune_bazaar");
        session.OpenSample();
        File.WriteAllText(Path.Combine(bench.Paths.SampleProject, "고친-것.txt"), "내가 고쳤다");

        await bench.InstallAsync(session, Player, version: "0.2.0");
        Bundle(bench, "0.2.0", "dune_bazaar", "moon_market");
        ProjectView open = session.Project()!.Project!;

        Assert.Equal(new ToolVersion(0, 2, 0), session.NewerSample(open));

        // 플레이어가 견본을 틀고 있으면 옮기지 않는다.
        Directory.CreateDirectory(Path.Combine(bench.Paths.SampleProject, ".ked"));
        using (FileStream held = new(Path.Combine(bench.Paths.SampleProject, PlayerLink.LockFileName), FileMode.Create, FileAccess.ReadWrite, FileShare.None))
        {
            ProjectRead refused = session.RenewSample();
            Assert.Null(refused.Project);
            Assert.Contains("플레이어가 견본을 틀고 있다", refused.Problem);
        }

        ProjectRead renewed = session.RenewSample();

        string kept = Path.Combine(bench.Paths.SamplesDirectory, "sample-project (옛것 2026-12-11)");
        Assert.Equal(kept, renewed.Kept);
        Assert.Equal(bench.Paths.SampleProject, renewed.Project!.Folder);
        Assert.NotNull(renewed.Project.Story);
        Assert.False(File.Exists(Path.Combine(bench.Paths.SampleProject, "고친-것.txt")));
        Assert.Equal("내가 고쳤다", File.ReadAllText(Path.Combine(kept, "고친-것.txt")));
        Assert.Equal("0.2.0", File.ReadAllText(bench.Paths.SampleOriginFile).Trim());
        Assert.Null(session.NewerSample(renewed.Project));

        // 같은 날 또 받으면 옛것의 이름이 겹치지 않는다.
        Assert.Equal(kept + " 2", session.RenewSample().Kept);
    }

    [Fact]
    public async Task 받은_판을_모르는_견본은_새_견본이_있는_것으로_보고_다른_프로젝트에는_묻지_않는다()
    {
        using Bench bench = new();
        LauncherSession session = bench.Open();
        await bench.InstallAsync(session, Player);
        Bundle(bench, "0.1.0", "dune_bazaar");
        ProjectView sample = session.OpenSample().Project!;
        File.Delete(bench.Paths.SampleOriginFile);

        Assert.Equal(new ToolVersion(0, 1, 0), session.NewerSample(sample));

        string mine = FakeProject.Make(bench.Work, "내-작품");
        ProjectView other = session.OpenProject(mine).Project!;
        Assert.False(session.IsSample(other.Folder));
        Assert.Null(session.NewerSample(other));
    }

    // 깐 플레이어의 묶음에 든 견본 — 그 판의 폴더 바로 아래.
    private static void Bundle(Bench bench, string version, params string[] stories)
    {
        Assert.True(ToolVersion.TryParse(version, out ToolVersion parsed));
        string bundled = FakeProject.Make(bench.Paths.VersionDirectory(Player, parsed), LauncherSession.SampleFolderName, "견본 작품", player: "0.1");

        foreach (string story in stories)
        {
            FakeProject.AddStory(bundled, story, staging: true, game: true);
        }
    }

    [Fact]
    public async Task 설치한_공용_Player만으로_작품을_만들지_않는다()
    {
        using Bench bench = new();
        LauncherSession session = bench.Open();

        ProjectRead bare = session.NewProject(Path.Combine(bench.Work, "첫-작품"));
        Assert.Null(bare.Project);
        await bench.InstallAsync(session, Player, version: "0.3.2");
        Assert.Null(session.NewProject(Path.Combine(bench.Work, "둘째-작품")).Project);
        Assert.Empty(session.RecentProjects);
    }

    [Theory]
    [InlineData("0.1", "0.1.0", true, "맞음")]
    [InlineData("0.1", "0.1.7", true, "맞음")]
    [InlineData("0.1", "0.2.0", true, "맞음")]
    [InlineData("0.1", "1.0.0", true, "맞음")]
    [InlineData("0.2", "0.1.9", false, "새 판이 필요함")]
    [InlineData("1.0", "0.9.0", false, "새 판이 필요함")]
    [InlineData("0.2.1", "0.2.0", true, "맞음")]
    [InlineData("0.1", null, false, "설치되지 않았습니다")]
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
        private const string Assets = "ked-fake-assets";
        private readonly TempFolder _temp = new();
        private readonly bool _assets;

        public Bench(bool assets = false)
        {
            _assets = assets;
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

        public LauncherSession Open(bool roles = true, Func<DateTimeOffset>? clock = null)
        {
            Dictionary<string, string> named = new()
            {
                [ToolsFile.WriterRole] = Writer,
                [ToolsFile.StagerRole] = Stager,
                [ToolsFile.RiggerRole] = Rigger,
                [ToolsFile.PlayerRole] = Player,
            };

            if (_assets)
            {
                named[ToolsFile.AssetsRole] = Assets;
            }

            ToolsFile tools = new(
                "fake-owner",
                _assets ? [Writer, Stager, Rigger, Player, Assets] : [Writer, Stager, Rigger, Player],
                Roles: roles ? named : null);

            return new LauncherSession(Paths, tools, new FolderReleaseSource(Source), Starter, new ToolVersion(0, 2, 0), clock, Locations);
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
