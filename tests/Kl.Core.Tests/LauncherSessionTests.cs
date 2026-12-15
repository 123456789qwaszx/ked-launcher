namespace Kl.Core.Tests;

/// <summary>화면이 부르는 길 그대로 — 지어낸 릴리스 폴더에서 끝에서 끝까지.</summary>
public sealed class LauncherSessionTests
{
    private const string A = "ked-fake-a";
    private const string B = "ked-fake-b";

    [Fact]
    public async Task 처음에는_모르고_새로_고치면_받을_판이_보인다()
    {
        using Bench bench = new(A);
        Fake.Release(bench.Source, A, "0.1.0", name: "Tool A");
        LauncherSession session = bench.Open();

        ToolCard before = Assert.Single(session.Cards());
        await session.RefreshAsync(CancellationToken.None);
        ToolCard after = Assert.Single(session.Cards());

        Assert.Equal(CardStatus.NotInstalledUnknown, before.Status);
        Assert.Equal(A, before.Title);
        Assert.Equal(CardStatus.NotInstalledAvailable, after.Status);
        Assert.Equal("Tool A", after.Title);
        Assert.Equal("지어낸 툴", after.Summary);
        Assert.Equal(new ToolVersion(0, 1, 0), after.Available);
        Assert.Equal("런타임 연출 코어 aaaaaaa1", after.PinLine);
        Assert.Null(after.Picked);
    }

    [Fact]
    public async Task 받으면_깔리고_그_판이_골라지고_실행된다()
    {
        using Bench bench = new(A);
        Fake.Release(bench.Source, A, "0.1.0");
        LauncherSession session = bench.Open();
        await session.RefreshAsync(CancellationToken.None);

        InstallResult result = await session.InstallAsync(A, null, CancellationToken.None);
        ToolCard card = Assert.Single(session.Cards());
        RunResult run = session.Run(A);

        Assert.True(result.Ok);
        Assert.Equal(CardStatus.UpToDate, card.Status);
        Assert.Equal(new ToolVersion(0, 1, 0), card.Picked);
        Assert.Null(card.Available);
        Assert.True(run.Ok);

        (string file, string directory) = Assert.Single(bench.Starter.Started);
        Assert.Equal(bench.Paths.VersionDirectory(A, new ToolVersion(0, 1, 0)), directory);
        Assert.Equal(Path.Combine(directory, Fake.Run), file);
    }

    [Fact]
    public async Task 새_판이_나오면_알리고_받으면_새_판이_골라진다_옛_판으로_돌아갈_수_있다()
    {
        using Bench bench = new(A);
        Fake.Release(bench.Source, A, "0.1.0");
        LauncherSession session = bench.Open();
        await session.RefreshAsync(CancellationToken.None);
        await session.InstallAsync(A, null, CancellationToken.None);

        Fake.Release(bench.Source, A, "0.2.0");
        await session.RefreshAsync(CancellationToken.None);
        ToolCard offered = Assert.Single(session.Cards());
        await session.InstallAsync(A, null, CancellationToken.None);
        ToolCard updated = Assert.Single(session.Cards());

        Assert.Equal(CardStatus.UpdateAvailable, offered.Status);
        Assert.Equal(new ToolVersion(0, 2, 0), offered.Available);
        Assert.Equal(new ToolVersion(0, 1, 0), offered.Picked);

        Assert.Equal(CardStatus.UpToDate, updated.Status);
        Assert.Equal(new ToolVersion(0, 2, 0), updated.Picked);
        Assert.Equal(new[] { new ToolVersion(0, 2, 0), new ToolVersion(0, 1, 0) }, updated.InstalledVersions.ToArray());

        session.Pick(A, new ToolVersion(0, 1, 0));
        session.Run(A);

        Assert.Equal(new ToolVersion(0, 1, 0), Assert.Single(session.Cards()).Picked);
        Assert.EndsWith(Path.Combine("0.1.0", Fake.Run), Assert.Single(bench.Starter.Started).File);

        // 다시 켜도 고른 판을 기억한다.
        Assert.Equal(new ToolVersion(0, 1, 0), Assert.Single(bench.Open().Cards()).Picked);
    }

    [Fact]
    public async Task 고른_판을_지우면_남은_가장_높은_판이_골라진다()
    {
        using Bench bench = new(A);
        Fake.Release(bench.Source, A, "0.1.0");
        LauncherSession session = bench.Open();
        await session.RefreshAsync(CancellationToken.None);
        await session.InstallAsync(A, null, CancellationToken.None);
        Fake.Release(bench.Source, A, "0.2.0");
        await session.RefreshAsync(CancellationToken.None);
        await session.InstallAsync(A, null, CancellationToken.None);

        RemoveResult removed = session.Remove(A, new ToolVersion(0, 2, 0));
        ToolCard card = Assert.Single(session.Cards());

        Assert.True(removed.Ok);
        Assert.Equal(new ToolVersion(0, 1, 0), card.Picked);
        Assert.Equal(CardStatus.UpdateAvailable, card.Status);
    }

    [Fact]
    public async Task 깔리지_않은_판은_고를_수_없고_깔린_것이_없으면_실행하지_못한다()
    {
        using Bench bench = new(A);
        Fake.Release(bench.Source, A, "0.1.0");
        LauncherSession session = bench.Open();
        await session.RefreshAsync(CancellationToken.None);

        session.Pick(A, new ToolVersion(9, 9, 9));
        RunResult run = session.Run(A);

        Assert.False(run.Ok);
        Assert.Empty(bench.Starter.Started);
    }

    [Fact]
    public async Task 고른_판끼리_짝이_다르면_양쪽_카드에_경고한다_판을_바꾸면_사라진다()
    {
        using Bench bench = new(A, B);
        Fake.Release(bench.Source, A, "0.1.0", commit: "1111111a", name: "Tool A");
        Fake.Release(bench.Source, B, "0.1.0", commit: "1111111a", name: "Tool B");
        LauncherSession session = bench.Open();
        await session.RefreshAsync(CancellationToken.None);
        await session.InstallAsync(A, null, CancellationToken.None);
        await session.InstallAsync(B, null, CancellationToken.None);

        Assert.All(session.Cards(), card => Assert.Empty(card.PinWarnings));

        Fake.Release(bench.Source, B, "0.2.0", commit: "2222222b", name: "Tool B");
        await session.RefreshAsync(CancellationToken.None);
        await session.InstallAsync(B, null, CancellationToken.None);
        IReadOnlyList<ToolCard> cards = session.Cards();

        string warningA = Assert.Single(cards[0].PinWarnings);
        Assert.Contains("이 판은 1111111a", warningA);
        Assert.Contains("Tool B은(는) 2222222b", warningA);
        Assert.Contains("Tool A은(는) 1111111a", Assert.Single(cards[1].PinWarnings));

        session.Pick(B, new ToolVersion(0, 1, 0));

        Assert.All(session.Cards(), card => Assert.Empty(card.PinWarnings));
    }

    [Fact]
    public async Task 한_툴이_닿지_않아도_다른_툴은_보인다()
    {
        using Bench bench = new(A, B);
        Fake.Release(bench.Source, A, "0.1.0");
        LauncherSession session = bench.Open();

        await session.RefreshAsync(CancellationToken.None);
        IReadOnlyList<ToolCard> cards = session.Cards();

        Assert.Equal(CardStatus.NotInstalledAvailable, cards[0].Status);
        Assert.Equal(CardStatus.NotInstalledUnknown, cards[1].Status);
        Assert.Contains("업데이트 확인 실패", Assert.Single(cards[1].Notices));
    }

    [Fact]
    public async Task 확인했는데_낸_판이_없으면_모른다가_아니라_없다고_한다()
    {
        using Bench bench = new(A);
        Directory.CreateDirectory(Path.Combine(bench.Source, A));
        LauncherSession session = bench.Open();

        await session.RefreshAsync(CancellationToken.None);
        ToolCard card = Assert.Single(session.Cards());

        Assert.Equal(CardStatus.NotReleased, card.Status);
        Assert.Empty(card.Notices);

        // 다시 켜면 받아 둔 목록으로 — 묻기 전에도 "없다"를 안다.
        Assert.Equal(CardStatus.NotReleased, Assert.Single(bench.Open().Cards()).Status);
    }

    [Fact]
    public async Task 받아_둔_목록은_다시_켰을_때_묻기_전에도_보인다()
    {
        using Bench bench = new(A);
        Fake.Release(bench.Source, A, "0.1.0");
        await bench.Open().RefreshAsync(CancellationToken.None);

        ToolCard card = Assert.Single(bench.Open().Cards());

        Assert.Equal(CardStatus.NotInstalledAvailable, card.Status);
    }

    [Fact]
    public async Task 이_PC용이_없는_판은_받기를_보이지_않는다()
    {
        using Bench bench = new(A);
        Fake.Release(bench.Source, A, "0.1.0", manifestJson: Fake.Manifest(A, "0.1.0", platform: "osx-arm64"));
        LauncherSession session = bench.Open();
        await session.RefreshAsync(CancellationToken.None);

        ToolCard card = Assert.Single(session.Cards());

        Assert.Equal(CardStatus.NotInstalledNoPackage, card.Status);
        Assert.Null(card.Available);
    }

    [Fact]
    public async Task 런처_자신의_새_판을_안다()
    {
        using Bench bench = new(A);
        Fake.Release(bench.Source, A, "0.1.0");
        Fake.Release(bench.Source, LauncherSession.SelfTool, "0.2.0", commit: null);
        LauncherSession older = bench.Open(new ToolVersion(0, 1, 0));
        LauncherSession same = bench.Open(new ToolVersion(0, 2, 0));

        await older.RefreshAsync(CancellationToken.None);
        await same.RefreshAsync(CancellationToken.None);

        Assert.Equal(new ToolVersion(0, 2, 0), older.NewerLauncher);
        Assert.Null(same.NewerLauncher);
    }

    [Fact]
    public async Task 받을_판을_모르면_받지_않는다()
    {
        using Bench bench = new(A);
        LauncherSession session = bench.Open();

        InstallResult result = await session.InstallAsync(A, null, CancellationToken.None);

        Assert.Equal(InstallOutcome.Failed, result.Outcome);
    }

    [Fact]
    public async Task 깔면_고른_판의_실행_파일_자리를_PC에_적고_판을_고르거나_지우면_따라_옮긴다()
    {
        using Bench bench = new(A, B);
        ToolsFile tools = Programs(("cli", A, "bin/cli.exe"), ("main", B, Fake.Run));
        Fake.Release(bench.Source, A, "0.1.0", extraEntries: new[] { "bin/cli.exe" });
        Fake.Release(bench.Source, B, "0.1.0");
        LauncherSession session = bench.Open(tools: tools);
        await session.RefreshAsync(CancellationToken.None);

        Assert.Null(bench.Locations.Read("cli"));

        await session.InstallAsync(A, null, CancellationToken.None);
        string first = Path.Combine(bench.Paths.VersionDirectory(A, new ToolVersion(0, 1, 0)), "bin/cli.exe");

        Assert.Equal(first, bench.Locations.Read("cli"));
        Assert.Equal(first, File.ReadAllText(bench.Locations.FileOf("cli")));
        Assert.Null(bench.Locations.Read("main"));

        Fake.Release(bench.Source, A, "0.2.0", extraEntries: new[] { "bin/cli.exe" });
        await session.RefreshAsync(CancellationToken.None);
        await session.InstallAsync(A, null, CancellationToken.None);
        string second = Path.Combine(bench.Paths.VersionDirectory(A, new ToolVersion(0, 2, 0)), "bin/cli.exe");

        Assert.Equal(second, bench.Locations.Read("cli"));

        session.Pick(A, new ToolVersion(0, 1, 0));
        Assert.Equal(first, bench.Locations.Read("cli"));

        session.Remove(A, new ToolVersion(0, 1, 0));
        Assert.Equal(second, bench.Locations.Read("cli"));

        // 남은 판이 없으면 자리 파일은 그대로다 — 가리키는 실행 파일이 없으니 읽는 쪽은 "찾지 못했다"로 본다.
        session.Remove(A, new ToolVersion(0, 2, 0));
        Assert.True(File.Exists(bench.Locations.FileOf("cli")));
        Assert.Null(bench.Locations.Read("cli"));
        Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(bench.Locations.FileOf("cli"))!, "*.tmp"));
    }

    [Fact]
    public async Task 고른_판에_그_실행_파일이_없으면_자리를_적지_않고_카드가_알린다()
    {
        using Bench bench = new(A);
        ToolsFile tools = Programs(("cli", A, "cli.exe"));
        Fake.Release(bench.Source, A, "0.1.0");
        LauncherSession session = bench.Open(tools: tools);
        await session.RefreshAsync(CancellationToken.None);

        Assert.DoesNotContain(Assert.Single(session.Cards()).Notices, notice => notice.Contains("cli.exe"));

        await session.InstallAsync(A, null, CancellationToken.None);

        Assert.False(File.Exists(bench.Locations.FileOf("cli")));
        Assert.Contains(Assert.Single(session.Cards()).Notices, notice => notice.StartsWith("이 판에는 cli.exe 파일이 없다"));
    }

    [Fact]
    public async Task 켤_때는_없는_자리와_죽은_자리만_메운다_살아_있는_자리는_덮지_않는다()
    {
        using Bench bench = new(A, B);
        ToolsFile tools = Programs(("a", A, Fake.Run), ("b", B, Fake.Run));
        Fake.Release(bench.Source, A, "0.1.0");
        Fake.Release(bench.Source, B, "0.1.0");
        LauncherSession first = bench.Open(tools: tools);
        await first.RefreshAsync(CancellationToken.None);
        await first.InstallAsync(A, null, CancellationToken.None);
        await first.InstallAsync(B, null, CancellationToken.None);

        // 누가 다른 자리의 것을 켰다(a — 살아 있는 자리), 자리 파일이 죽은 자리를 가리킨다(b).
        string elsewhere = Path.Combine(bench.Source, "built-from-source.exe");
        File.WriteAllText(elsewhere, "x");
        bench.Locations.Write("a", elsewhere);
        bench.Locations.Write("b", Path.Combine(bench.Source, "gone.exe"));

        bench.Open(tools: tools);

        Assert.Equal(elsewhere, bench.Locations.Read("a"));
        Assert.Equal(Path.Combine(bench.Paths.VersionDirectory(B, new ToolVersion(0, 1, 0)), Fake.Run), bench.Locations.Read("b"));
    }

    private static ToolsFile Programs(params (string Name, string Tool, string File)[] programs)
        => new(
            "fake-owner",
            programs.Select(p => p.Tool).Distinct().ToList(),
            Programs: programs.ToDictionary(p => p.Name, p => new ProgramFile(p.Tool, p.File)));

    private sealed class Bench : IDisposable
    {
        private readonly TempFolder _temp = new();
        private readonly string[] _tools;

        public Bench(params string[] tools)
        {
            _tools = tools;
            Source = _temp.Sub("source");
            Paths = new LauncherPaths(_temp.Sub("launcher"));
            Locations = new ProgramLocations(Path.Combine(_temp.Root, "programs"));
        }

        /// <summary>PC의 자리 파일 — 시험은 임시 폴더에 둔다.</summary>
        public ProgramLocations Locations { get; }

        public string Source { get; }

        public LauncherPaths Paths { get; }

        public FakeStarter Starter { get; } = new();

        public LauncherSession Open(ToolVersion? launcherVersion = null, ToolsFile? tools = null)
            => new(
                Paths, tools ?? Fake.Tools(_tools), new FolderReleaseSource(Source), Starter, launcherVersion ?? new ToolVersion(0, 1, 0),
                locations: Locations);

        public void Dispose() => _temp.Dispose();
    }
}
