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
    private const string Graph = """
        {"ChapterId":"ch_open","StartEpisodeId":"e1","Nodes":[{"EpisodeId":"e1","DialogueEntryId":"Start","NextOptions":[{"TargetEpisodeId":"e2"}]},
        {"EpisodeId":"e2","DialogueEntryId":"End","NextOptions":[]}]}
        """;

    public DistributionTests()
    {
        var paths = new LauncherPaths(temp.Sub("launcher"));
        session = new(paths, new ToolsFile("owner", [Fake.Tool]), new FolderReleaseSource(temp.Root), new FakeStarter(), new(0, 8, 2));
        var package = session.InstallTemplate(TemplateFixture.Package(temp, "classic")).Package!;
        var created = session.CreateTemplateProject(package, temp.Root, "제작 중", false);
        root = session.OpenProject(created.Project!.Folder).Project!.Folder;
        game = Path.Combine(root, "game", "script");
        chapter = Path.Combine(game, "ch_open.progression.json");
        File.WriteAllText(chapter, Graph);
        code = Path.Combine(game, "open.yarn");
        File.WriteAllText(code, "title: Start\n---\n안녕 #line:a\n===\ntitle: End\n---\n끝 #line:b\n===\n");
        player = Path.Combine(paths.Root, "templates", package.Manifest.TemplateId, package.Manifest.Version, "Player", "KedPlayer.exe");
        string entry = Path.Combine(Directory.CreateDirectory(Path.Combine(paths.Root, "export")).FullName, "KedStart.exe");
        File.WriteAllText(entry, "starter");
    }

    public void Dispose() => temp.Dispose();

    private DistributionReview Inspect()
    {
        var (review, error) = session.ReviewDistribution(root);
        Assert.Null(error);
        return Assert.IsType<DistributionReview>(review);
    }

    private string Export(string title)
    {
        var (file, error) = session.ExportDistribution(Inspect().ConfirmTerms(), temp.Root, title);
        Assert.Null(error);
        string folder = temp.Sub(title);
        ZipFile.ExtractToDirectory(file!, folder);
        return folder;
    }

    [Fact]
    public void R03TemplateAndBothEmojiSourcesUseOriginalSpelling()
    {
        string[] images = ["assets/backgrounds/항구/Day.PNG", "assets/emojis/Red/Heart.png", "assets/emojis/Blue/Heart.PNG"];
        foreach (string path in images)
        {
            var file = Path.Combine(root, path);
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllBytes(file, Convert.FromBase64String(
                "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII="));
        }
        var declaration = Path.Combine(root, "game/template-assets.json");
        const string asset = """{"kind":"Background","key":"항구/day"}""";
        const string valid = """{"format":"ked-template-assets/1","templateId":"ked-template-classic","assets":[""" + asset + "]}";
        File.WriteAllText(Path.Combine(root, "game/emojis.json"), """
            {"emojis":[{"name":"heart","rigs":[{"sprite":"red/heart"}],
             "clips":[{"tracks":[{"channel":"sprite","keys":[{"s":"blue/heart"}]}]}]}]}
            """);
        var uses = session.ResourcesFor(session.Project()!.Project!).Uses.Where(u => u.Role == "이모지").ToArray();
        Assert.Equal(images.Skip(1), uses.Select(u => u.Path));
        Assert.All(uses, u => Assert.False(u.Missing));
        File.Delete(declaration);
        Assert.NotNull(session.CheckDistribution(root, false).Problem);
        foreach (string broken in new[] { valid.Replace("classic", "cycle"), valid.Replace(asset, asset + "," + asset),
            valid.Replace("항구/day", "항구/Day"), valid.Replace("항구/day", "missing") })
        {
            File.WriteAllText(declaration, broken);
            Assert.NotNull(session.CheckDistribution(root, true).Problem);
        }
        File.WriteAllText(declaration, valid);
        var review = Inspect();
        foreach (string path in images) Assert.Contains(path, review.Content);
        File.Delete(Path.Combine(root, images[2]));
        Assert.Contains("blue/heart", session.CheckDistribution(root, false).Problem);
    }

    [Fact]
    public void R03RejectsForeignStaleAndFailedReads()
    {
        var response = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "r03/usage.json")))!;
        response["ok"] = true;
        var id = response["projectId"]!.GetValue<string>();
        var path = response["project"]!.GetValue<string>();
        var hash = new string('a', 64);
        void Read() => ScriptReferences.Validate(response.ToJsonString(), path, id, hash, ["game/script/z_depart_room.yarn"]);
        Assert.Throws<InvalidDataException>(Read);
        response["fingerprint"] = hash;
        Read();
        foreach (var key in new[] { "project", "projectId", "format" })
        {
            var old = response[key]!.GetValue<string>();
            response[key] = "other";
            Assert.Throws<InvalidDataException>(Read);
            response[key] = old;
        }
        response["problems"] = new System.Text.Json.Nodes.JsonArray("failed");
        Assert.Throws<InvalidDataException>(Read);
    }

    [Fact]
    public void PortablePackageHasNoEditingFilesOrOtherStoriesAndLaunchesFromMovedFolder()
    {
        File.WriteAllText(Path.Combine(game, "unexpected.txt"), "private");
        File.WriteAllText(Path.Combine(root, "player-request.json"), "{}");
        var review = Inspect();
        Assert.Equal(2, review.Episodes);
        Assert.Equal(2, review.Lines);
        Assert.Equal(4, review.Content.Length);
        Assert.Equal(5, review.Runtime.Length);
        Assert.Contains("Player/Notices.txt", review.Credits);
        string folder = Export("배포 시험");
        string moved = Path.Combine(temp.Root, "새 위치");
        Directory.Move(folder, moved);
        var start = GameStart.Prepare(moved);
        Assert.False(start.UseShellExecute);
        Assert.Equal(Path.Combine(moved, "Player", "KedPlayer.exe"), start.FileName);
        Assert.Equal("1", start.Environment["KED_PLAYER_SKIP_REGISTRATION"]);
        Assert.Equal(Path.Combine(moved, "Player"), start.WorkingDirectory);
        Assert.Equal("starter", File.ReadAllText(Path.Combine(moved, "배포 시험.exe")));
        Assert.Equal(["--project", start.ArgumentList[1], "--ked-launch", "distributionHome"], start.ArgumentList);
        Assert.StartsWith(Path.Combine(moved, "Content"), start.ArgumentList[1]);
        Assert.Equal(14, Directory.GetFiles(moved, "*", SearchOption.AllDirectories).Length);
        Assert.DoesNotContain(temp.Root, File.ReadAllText(Path.Combine(moved, "start.json")));
        Assert.False(Directory.Exists(Path.Combine(start.ArgumentList[1], "story")));
        Assert.False(File.Exists(Path.Combine(start.ArgumentList[1], "game/script/unexpected.txt")));
        Assert.Null(KedProject.Read(start.ArgumentList[1]).Project);
        File.WriteAllText(start.FileName, "changed");
        Assert.Throws<InvalidDataException>(() => GameStart.Prepare(moved));
    }

    [Fact]
    public void StartupRequiresDistributionManifestAndIndex()
    {
        var folder = Export("검사");
        var content = GameStart.Prepare(folder).ArgumentList[1];
        var path = Path.Combine(content, KedProject.FileName);
        var shipped = File.ReadAllBytes(path);
        File.Copy(Path.Combine(root, KedProject.FileName), path, true);
        Assert.Throws<InvalidDataException>(() => GameStart.Prepare(folder));
        File.WriteAllBytes(path, shipped);
        File.Delete(Path.Combine(content, "game/script/index.json"));
        Assert.Throws<FileNotFoundException>(() => GameStart.Prepare(folder));
    }

    [Fact]
    public void DifferentEditionsShareProjectIdentityAndCannotOverwrite()
    {
        string a = GameStart.Prepare(Export("하나")).ArgumentList[1];
        string b = GameStart.Prepare(Export("둘")).ArgumentList[1];
        Assert.NotEqual(Path.GetFileName(a), Path.GetFileName(b));
        foreach (var edition in new[] { a, b })
        {
            using var shipped = System.Text.Json.JsonDocument.Parse(File.ReadAllBytes(Path.Combine(edition, KedProject.FileName)));
            Assert.Equal(KedProject.Read(root).Project!.ProjectId, shipped.RootElement.GetProperty("projectId").GetString());
        }
        Assert.NotNull(session.ExportDistribution(Inspect().ConfirmTerms(), temp.Root, "하나").Problem);
        Assert.NotNull(session.ExportDistribution(Inspect().ConfirmTerms(), temp.Root, "../escape").Problem);
        Assert.NotNull(session.ExportDistribution(Inspect().ConfirmTerms(), root, "원본").Problem);
        Assert.Empty(Directory.GetFiles(temp.Root, "*.part"));
    }

    [Theory]
    [InlineData("e2", "missing")]
    [InlineData("End", "Absent")]
    public void BrokenBranchesBlockReview(string from, string to)
    {
        string field = from == "End" ? "DialogueEntryId" : "TargetEpisodeId";
        File.WriteAllText(chapter, Graph.Replace($"{field}\":\"{from}", $"{field}\":\"{to}"));
        Assert.NotNull(session.ReviewDistribution(root).Problem);
    }

    [Theory]
    [InlineData("<<at start bg_spawn main night>>")]
    [InlineData("<<at start cast hero sol a 01>>")]
    [InlineData("<<at in bgm audio/theme>>")]
    [InlineData("<<detour Unknown>>")]
    public void MissingStaticReferencesBlockReview(string command)
    {
        File.WriteAllText(code, File.ReadAllText(code).Replace("안녕", command + "\n안녕"));
        Assert.NotNull(session.ReviewDistribution(root).Problem);
    }

    [Fact]
    public void CustomFileListStaysInsideTheBuildAndRejectsStaleReview()
    {
        string folder = Path.GetDirectoryName(player)!;
        string list = Path.Combine(folder, "ked-runtime-files.json");
        File.WriteAllText(list, """["../private.txt"]""");
        Assert.NotNull(session.ReviewDistribution(root).Problem);
        File.Delete(list);
        var review = Inspect();
        Assert.Contains("UnityPlayer.dll", review.Runtime);
        File.WriteAllText(player, "other");
        Assert.NotNull(session.ExportDistribution(review.ConfirmTerms(), temp.Root, "changed").Problem);
        Assert.False(File.Exists(Path.Combine(temp.Root, "changed.zip")));
        Assert.NotNull(session.ReviewDistribution(root).Problem);
    }

    [Fact]
    public void UnreferencedAudioRequiresExplicitChoice()
    {
        var audio = Directory.CreateDirectory(Path.Combine(root, "assets", "audio"));
        File.WriteAllBytes(Path.Combine(audio.FullName, "unused.wav"), [.. "RIFF0000WAVE"u8, .. new byte[32]]);
        Assert.DoesNotContain("assets/audio/unused.wav", Inspect().Content);
        Assert.Contains("assets/audio/unused.wav", session.ReviewDistribution(root, true).Review!.Content);
    }

    [Fact]
    public void StartupRejectsPathsOutsidePlayer()
    {
        string folder = Export("경로 검사");
        string info = Path.Combine(folder, GameStart.FileName);
        File.WriteAllText(info, File.ReadAllText(info).Replace("KedPlayer.exe", "../Elsewhere.exe"));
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
        var result = session.ExportDistribution(review.ConfirmTerms(), temp.Root, "보관", cancel.Token, new StopAfterEntry(cancel));
        Assert.Null(result.File);
        Assert.Contains("취소", result.Problem);
        Assert.Empty(Directory.GetFiles(temp.Root, "*.part"));
        Assert.False(File.Exists(Path.Combine(temp.Root, "보관.zip")));
        var zip = session.ExportDistribution(Inspect().ConfirmTerms(), temp.Root, "보관").File!;
        byte[] before = File.ReadAllBytes(zip);
        Assert.Null(session.ExportDistribution(Inspect().ConfirmTerms(), temp.Root, "보관").File);
        Assert.Equal(before, File.ReadAllBytes(zip));
    }

    [Fact]
    public void MissingWaveIsActionableAndLockedContentBlocksPublication()
    {
        File.WriteAllText(code, File.ReadAllText(code).Replace("안녕", "<<at start sfx bell>>\n안녕"));
        var check = session.CheckDistribution(root, false);
        Assert.Null(check.Review);
        Assert.Equal("assets/audio/bell.wav", Assert.Single(check.Missing));
        var dir = Directory.CreateDirectory(Path.Combine(root, "assets", "audio"));
        File.WriteAllBytes(Path.Combine(dir.FullName, "bell.wav"), [.. "RIFF0000WAVE"u8, .. new byte[32]]);
        var review = Inspect();
        using (File.Open(code, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            Assert.Null(session.ExportDistribution(review.ConfirmTerms(), temp.Root, "잠금").File);
        Assert.Empty(Directory.GetFiles(temp.Root, "*.part"));
        Assert.NotNull(session.ExportDistribution(Inspect().ConfirmTerms(), temp.Root, "잠금").File);
    }

    private sealed class StorageFailure : IProgress<int>
    {
        public void Report(int value) => throw new IOException("저장 공간 부족 시험");
    }

    [Fact]
    public void OutputIoFailureAfterWritingAnEntryDoesNotExposePartialArchives()
    {
        var result = session.ExportDistribution(Inspect().ConfirmTerms(), temp.Root, "실패", progress: new StorageFailure());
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
