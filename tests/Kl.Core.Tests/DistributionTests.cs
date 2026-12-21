using System.IO.Compression;

namespace Kl.Core.Tests;

public sealed class DistributionTests : IDisposable
{
    private readonly TempFolder temp = new();
    private readonly LauncherSession session;
    private readonly string root;
    private readonly string game;
    private readonly string player;
    private readonly string code;
    private readonly string chapter;
    private const string Story = "여름 밤";
    private const string Graph = """
        {"StartEpisodeId":"e1","Nodes":[{"EpisodeId":"e1","DialogueEntryId":"Start","NextOptions":[{"TargetEpisodeId":"e2"}]},
        {"EpisodeId":"e2","DialogueEntryId":"End","NextOptions":[]}]}
        """;

    public DistributionTests()
    {
        var paths = new LauncherPaths(temp.Sub("launcher"));
        session = new(paths, new ToolsFile("owner", [Fake.Tool]), new FolderReleaseSource(temp.Root), new FakeStarter(), new(0, 5, 0));
        root = FakeProject.Make(temp.Root, "제작 중", player: "0.6");
        FakeProject.AddStory(root, Story, manuscript: false, game: true);
        game = Path.Combine(root, "game", "story", Story);
        chapter = Directory.GetFiles(game).Single();
        File.WriteAllText(chapter, Graph);
        code = Path.Combine(game, "night.yarn");
        File.WriteAllText(code, "title: Start\n---\n안녕 #line:a\n===\ntitle: End\n---\n끝 #line:b\n===\n");
        player = Path.Combine(temp.Sub("custom build"), "My Player.exe");
        File.WriteAllText(player, "player");
        string entry = Path.Combine(Directory.CreateDirectory(Path.Combine(paths.Root, "export")).FullName, "KedStart.exe");
        File.WriteAllText(entry, "starter");
        var item = session.RegisterPlayer("moon", "2.0.0", "0.6", player).Item!;
        Assert.Null(session.ListLocally(item, new Listing("달빛", "개발팀", "연습용")).Problem);
        File.Delete(Path.Combine(paths.LibraryDirectory, item.FileName));
        Assert.Null(session.Collect(Assert.Single(session.MarketContents().Items)).Problem);
        Assert.Null(session.ApplyContent(root, item).Problem);
        var project = KedProject.Read(root).Project!;
        Assert.Null(session.SelectPlayer(project, session.SelectedPlayer(project), item.Player));
    }

    public void Dispose() => temp.Dispose();

    private DistributionReview Inspect()
    {
        var (review, error) = session.ReviewDistribution(root, Story);
        Assert.Null(error);
        return Assert.IsType<DistributionReview>(review);
    }

    private string Export(string title)
    {
        var (file, error) = session.ExportDistribution(Inspect(), temp.Root, title);
        Assert.Null(error);
        string folder = temp.Sub(title);
        ZipFile.ExtractToDirectory(file!, folder);
        return folder;
    }

    [Fact]
    public void PortablePackageHasNoEditingFilesOrOtherStoriesAndLaunchesFromMovedFolder()
    {
        File.WriteAllText(Path.Combine(game, "unexpected.txt"), "private");
        File.WriteAllText(Path.Combine(root, "player-request.json"), "{}");
        File.WriteAllText(Path.Combine(Path.GetDirectoryName(player)!, "personal.txt"), "private");
        FakeProject.AddStory(root, "다른 이야기", game: true);
        var review = Inspect();
        Assert.Equal(2, review.Episodes);
        Assert.Equal(2, review.Lines);
        Assert.Equal(2, review.Content.Length);
        Assert.Single(review.Runtime);
        Assert.Contains("개발팀", review.Credits);
        string folder = Export("배포 시험");
        string moved = Path.Combine(temp.Root, "새 위치");
        Directory.Move(folder, moved);
        var start = GameStart.Prepare(moved);
        Assert.False(start.UseShellExecute);
        Assert.Equal(Path.Combine(moved, "Player", "My Player.exe"), start.FileName);
        Assert.Equal("1", start.Environment["KED_PLAYER_SKIP_REGISTRATION"]);
        Assert.Equal(Path.Combine(moved, "Player"), start.WorkingDirectory);
        Assert.Equal("starter", File.ReadAllText(Path.Combine(moved, "배포 시험.exe")));
        Assert.Equal(["--project", start.ArgumentList[1], "--story", Story], start.ArgumentList);
        Assert.StartsWith(Path.Combine(moved, "Content"), start.ArgumentList[1]);
        Assert.Equal(8, Directory.GetFiles(moved, "*", SearchOption.AllDirectories).Length);
        Assert.DoesNotContain(temp.Root, File.ReadAllText(Path.Combine(moved, "start.json")));
        Assert.DoesNotContain("다른 이야기", File.ReadAllText(Path.Combine(moved, "Credits.txt")));
        File.WriteAllText(start.FileName, "changed");
        Assert.Throws<InvalidDataException>(() => GameStart.Prepare(moved));
    }

    [Fact]
    public void DifferentExportsHaveSeparateSaveIdentitiesAndCannotOverwrite()
    {
        string a = GameStart.Prepare(Export("하나")).ArgumentList[1];
        string b = GameStart.Prepare(Export("둘")).ArgumentList[1];
        Assert.NotEqual(Path.GetFileName(a), Path.GetFileName(b));
        Assert.NotNull(session.ExportDistribution(Inspect(), temp.Root, "하나").Problem);
        Assert.NotNull(session.ExportDistribution(Inspect(), temp.Root, "../escape").Problem);
        Assert.NotNull(session.ExportDistribution(Inspect(), root, "원본").Problem);
        Assert.Empty(Directory.GetFiles(temp.Root, "*.part"));
    }

    [Theory]
    [InlineData("e2", "missing")]
    [InlineData("End", "Absent")]
    public void BrokenBranchesBlockReview(string from, string to)
    {
        string field = from == "End" ? "DialogueEntryId" : "TargetEpisodeId";
        File.WriteAllText(chapter, Graph.Replace($"{field}\":\"{from}", $"{field}\":\"{to}"));
        Assert.NotNull(session.ReviewDistribution(root, Story).Problem);
    }

    [Theory]
    [InlineData("<<at start bg_spawn main night>>")]
    [InlineData("<<at start cast hero sol a 01>>")]
    [InlineData("<<at in bgm audio/theme>>")]
    [InlineData("<<detour Unknown>>")]
    public void MissingStaticReferencesBlockReview(string command)
    {
        File.WriteAllText(code, File.ReadAllText(code).Replace("안녕", command + "\n안녕"));
        Assert.NotNull(session.ReviewDistribution(root, Story).Problem);
    }

    [Fact]
    public void CustomFileListStaysInsideTheBuildAndRejectsStaleReview()
    {
        string folder = Path.GetDirectoryName(player)!;
        string list = Path.Combine(folder, "ked-runtime-files.json");
        File.WriteAllText(list, """["../private.txt"]""");
        Assert.NotNull(session.ReviewDistribution(root, Story).Problem);
        File.WriteAllText(list, """["data.bin"]""");
        Assert.NotNull(session.ReviewDistribution(root, Story).Problem);
        File.WriteAllText(Path.Combine(folder, "data.bin"), "before");
        var review = Inspect();
        Assert.Contains("data.bin", review.Runtime);
        File.WriteAllText(Path.Combine(folder, "data.bin"), "after");
        Assert.NotNull(session.ExportDistribution(review, temp.Root, "changed").Problem);
        Assert.False(File.Exists(Path.Combine(temp.Root, "changed.zip")));
        File.WriteAllText(player, "other");
        Assert.NotNull(session.ReviewDistribution(root, Story).Problem);
    }

    [Fact]
    public void UnreferencedAudioRequiresExplicitChoice()
    {
        var audio = Directory.CreateDirectory(Path.Combine(root, "assets", "audio"));
        File.WriteAllBytes(Path.Combine(audio.FullName, "unused.wav"), [.. "RIFF0000WAVE"u8, .. new byte[32]]);
        Assert.DoesNotContain("assets/audio/unused.wav", Inspect().Content);
        Assert.Contains("assets/audio/unused.wav", session.ReviewDistribution(root, Story, true).Review!.Content);
    }

    [Theory]
    [InlineData(6)]
    [InlineData(7)]
    public void KnownPlayerUsesItsOwnAnchorCommands(int minor)
    {
        var known = PlayerTemplate.Standard(new(0, minor, 0));
        Assert.Null(DistributionCommands.Check(known, new HashSet<string> { "cast", "bg_spawn", "place" }));
        var commands = new HashSet<string> { "future_action" };
        Assert.Throws<InvalidDataException>(() => DistributionCommands.Check(known, commands));
        Assert.NotNull(DistributionCommands.Check(PlayerTemplate.Standard(new(0, 8, 0)), commands));
    }

    [Fact]
    public void StartupRejectsPathsOutsidePlayer()
    {
        string folder = Export("경로 검사");
        string info = Path.Combine(folder, GameStart.FileName);
        File.WriteAllText(info, File.ReadAllText(info).Replace("My Player.exe", "../Elsewhere.exe"));
        Assert.Throws<InvalidDataException>(() => GameStart.Prepare(folder));
    }

    private sealed class StopAfterEntry(CancellationTokenSource source) : IProgress<int>
    {
        public void Report(int value) { if (value == 1) source.Cancel(); }
    }

    [Fact]
    public void CancellingDuringZipCleansTemporaryOutputAndAllowsRetry()
    {
        var review = Inspect();
        using var cancel = new CancellationTokenSource();
        var result = session.ExportDistribution(review, temp.Root, "보관", cancel.Token, new StopAfterEntry(cancel));
        Assert.Null(result.File);
        Assert.Contains("취소", result.Problem);
        Assert.Empty(Directory.GetFiles(temp.Root, "*.part"));
        Assert.False(File.Exists(Path.Combine(temp.Root, "보관.zip")));
        var zip = session.ExportDistribution(Inspect(), temp.Root, "보관").File!;
        byte[] before = File.ReadAllBytes(zip);
        Assert.Null(session.ExportDistribution(Inspect(), temp.Root, "보관").File);
        Assert.Equal(before, File.ReadAllBytes(zip));
    }

    [Fact]
    public void MissingWaveIsActionableAndLockedContentBlocksPublication()
    {
        File.WriteAllText(code, File.ReadAllText(code).Replace("안녕", "<<at start sfx bell>>\n안녕"));
        var check = session.CheckDistribution(root, Story, false);
        Assert.Null(check.Review);
        Assert.Equal("assets/audio/bell.wav", Assert.Single(check.Missing));
        var dir = Directory.CreateDirectory(Path.Combine(root, "assets", "audio"));
        File.WriteAllBytes(Path.Combine(dir.FullName, "bell.wav"), [.. "RIFF0000WAVE"u8, .. new byte[32]]);
        var review = Inspect();
        using (File.Open(code, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            Assert.Null(session.ExportDistribution(review, temp.Root, "잠금").File);
        Assert.Empty(Directory.GetFiles(temp.Root, "*.part"));
        Assert.NotNull(session.ExportDistribution(Inspect(), temp.Root, "잠금").File);
    }

    private sealed class StorageFailure : IProgress<int>
    {
        public void Report(int value) => throw new IOException("저장 공간 부족 시험");
    }

    [Fact]
    public void OutputIoFailureAfterWritingAnEntryDoesNotExposePartialArchives()
    {
        var result = session.ExportDistribution(Inspect(), temp.Root, "실패", progress: new StorageFailure());
        Assert.Null(result.File);
        Assert.Contains("공간 부족", result.Problem);
        Assert.Empty(Directory.GetFiles(temp.Root, "*.part"));
        Assert.False(File.Exists(Path.Combine(temp.Root, "실패.zip")));
    }

    [Fact]
    public void RegistrationWarningIsSpecificToTheAffectedBuild()
    {
        const string name = "Player/KedPlayer_Data/Managed/Assembly-CSharp.dll";
        const string old = "dbccfa3faae05fe53fe7feb6381f8fb58e00e424707dba0624b6cfd97c404053";
        Assert.True(LauncherSession.ChangesPlayerRegistration(name, old));
        Assert.False(LauncherSession.ChangesPlayerRegistration(name, new string('0', 64)));
        Assert.False(LauncherSession.ChangesPlayerRegistration("Content/example", old));
    }
}
