using System.IO.Compression;
using System.Text.Json;

namespace Kl.Core.Tests;

public sealed partial class TemplateIntegrationTests : IDisposable
{
    private readonly TempFolder temp = new();
    private readonly LauncherPaths paths;
    private readonly LauncherSession session;
    private readonly FakeStarter starter = new();
    private readonly string classic, cycle;

    public TemplateIntegrationTests()
    {
        paths = new(temp.Sub("launcher"));
        session = NewSession();
        classic = TemplateFixture.Package(temp, "classic");
        cycle = TemplateFixture.Package(temp, "cycle");
        File.WriteAllText(Path.Combine(temp.Sub("launcher/export"), "KedStart.exe"), "stub");
    }

    private LauncherSession NewSession() => new(paths, new ToolsFile("owner", [Fake.Tool], Roles: new Dictionary<string, string> { [ToolsFile.StagerRole] = Fake.Tool }),
        new FolderReleaseSource(temp.Root), starter, new(0, 8, 2));

    public void Dispose() => temp.Dispose();

    private InstalledTemplate Install(string source)
    {
        var result = session.InstallTemplate(source);
        Assert.Null(result.Problem);
        return Assert.IsType<InstalledTemplate>(result.Package);
    }

    private ProjectView Create(InstalledTemplate installed, string name = "나의 작품", bool sample = false)
    {
        var read = session.CreateTemplateProject(installed, temp.Root, name, sample);
        Assert.Null(read.Problem);
        var project = session.OpenProject(read.Project!.Folder).Project!;
        Assert.True(session.SelectStory(project.Folder, installed.Manifest.Story));
        return project;
    }

    private static string Manifest(string root) => Path.Combine(root, TemplateManifest.FileName);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ClassicExportsArtworkAndMusicOutsideTheScript(bool allAssets)
    {
        string root = Create(Install(classic)).Folder;
        var required = new Dictionary<string, byte[]>
        {
            ["game/archive.json"] = """
                {"version":1,"album":{"photo":"사진"},"scenes":{"open":{"picture":"scene"}},
                 "notes":[{"picture":"note"}],"epilogues":[{"picture":"after"}]}
                """u8.ToArray(),
            ["game/ending.json"] = """{"version":1,"picture":"sunset","music":"reply","message":"끝"}"""u8.ToArray()
        };
        byte[] png = Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=");
        foreach (string image in new[] { "backgrounds/cover", "title/logo", "backgrounds/photo", "backgrounds/scene",
            "backgrounds/note", "backgrounds/after", "backgrounds/sunset", "music/title", "music/reply", "music/bgm/night" })
            required[$"assets/{image}.png"] = png;
        foreach (string sound in new[] { "title", "reply", "bgm/night" })
            required[$"assets/audio/{sound}.wav"] = [.. "RIFF0000WAVE"u8, .. new byte[32]];
        string yarn = Path.Combine(root, "game/story/classic/open.yarn");
        File.WriteAllText(yarn, File.ReadAllText(yarn).Replace("---", "---\n<<at start bgm audio/bgm/night>>"));
        foreach (var (path, bytes) in required)
        {
            string file = Path.Combine(root, path);
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllBytes(file, bytes);
        }
        File.WriteAllBytes(Path.Combine(root, "assets/music/unrelated.png"), png);
        File.WriteAllBytes(Path.Combine(root, "assets/title/draft.png"), png);
        File.WriteAllBytes(Path.Combine(root, "assets/backgrounds/unused.png"), png);
        var (review, issue) = session.ReviewDistribution(root, "classic", allAssets);
        Assert.Null(issue);
        var (fileName, problem) = session.ExportDistribution(review!, temp.Root, "배포");
        Assert.Null(problem);
        using var zip = ZipFile.OpenRead(fileName!);
        using var startStream = zip.GetEntry("start.json")!.Open();
        using var start = JsonDocument.Parse(startStream);
        string prefix = $"Content/{start.RootElement.GetProperty("edition").GetString()}/";
        var missing = required.Keys.Where(k => zip.GetEntry(prefix + k) == null).ToArray();
        Assert.True(missing.Length == 0, string.Join(", ", missing));
        foreach (var (path, bytes) in required)
        {
            using var stream = zip.GetEntry(prefix + path)!.Open();
            using var actual = new MemoryStream();
            stream.CopyTo(actual);
            Assert.Equal(bytes, actual.ToArray());
        }
        Assert.Null(zip.GetEntry(prefix + "assets/music/unrelated.png"));
        Assert.Null(zip.GetEntry(prefix + "assets/title/draft.png"));
        Assert.Equal(allAssets, zip.GetEntry(prefix + "assets/backgrounds/unused.png") != null);
        foreach (string path in new[] { "assets/backgrounds/cover.png", "assets/audio/reply.wav" })
        {
            File.AppendAllText(Path.Combine(root, path), "changed");
            Assert.Contains("다시 검사", session.ExportDistribution(review!, temp.Root, "변경됨").Problem);
            File.WriteAllBytes(Path.Combine(root, path), required[path]);
        }
    }

    [Theory]
    [InlineData("archive", """{"version":1,"album":{"absent":"사진"}}""", "album.absent")]
    [InlineData("archive", """{"version":1,"scenes":{"intro":{"picture":"../outside"}}}""", "scenes.intro.picture")]
    [InlineData("archive", """{"version":1,"notes":[{"picture":"C:/outside"}]}""", "notes[0].picture")]
    [InlineData("archive", """{"version":1,"epilogues":[{"picture":"missing"}]}""", "epilogues[0].picture")]
    [InlineData("ending", """{"version":1,"music":"reply","message":"끝"}""", "music")]
    [InlineData("ending", """{"version":1,"music":"wrong.mp3","message":"끝"}""", "wrong.mp3")]
    [InlineData("ending", """{"version":1,"picture":"folder/key","message":"끝"}""", "picture")]
    [InlineData("ending", """{"version":2}""", "version")]
    [InlineData("ending", "{", "JSON")]
    public void BrokenClassicReferencesBlockOnlyExport(string section, string json, string key)
    {
        string relative = $"game/{section}.json";
        var manifest = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllBytes(Manifest(classic)))!;
        foreach (string folder in new[] { "sample-project", "Starter" })
        {
            string path = folder + "/" + relative;
            File.WriteAllText(Path.Combine(classic, path), json);
            manifest["files"]!.AsArray().Add(new System.Text.Json.Nodes.JsonObject
            {
                ["path"] = path, ["sha256"] = CastingFile.Hash(System.Text.Encoding.UTF8.GetBytes(json))
            });
        }
        File.WriteAllText(Manifest(classic), manifest.ToJsonString());
        var work = Create(Install(classic));
        foreach (bool all in new[] { false, true })
        {
            var check = session.CheckDistribution(work.Folder, "classic", all);
            Assert.Null(check.Review);
            Assert.Contains(relative, check.Problem);
            Assert.Contains(key, check.Problem);
            if (key == "music") Assert.Equal("assets/audio/reply.wav", Assert.Single(check.Missing));
        }
        Assert.True(session.StartGame(work.Folder, "classic").Ok);
    }

    [Fact]
    public void SummerMinimumRejectsPreFixLauncher()
    {
        byte[] manifest = System.Text.Encoding.UTF8.GetBytes(
            File.ReadAllText(Manifest(classic)).Replace("0.8.2", "0.9.1"));
        Assert.Throws<InvalidDataException>(() => TemplateManifest.Parse(manifest, new(0, 9, 0)));
        Assert.Equal("0.9.1", TemplateManifest.Parse(manifest, LauncherSession.DevelopmentVersion).MinimumLauncher);
    }

    [Fact]
    public void FolderZipExpectedDigestParallelVersionsAndNoSilentFallback()
    {
        var a = Install(classic);
        var project = Create(a);
        Assert.Null(session.InstallTemplate(cycle, a.Fingerprint).Package);
        var zip = Path.Combine(temp.Root, "cycle.zip");
        ZipFile.CreateFromDirectory(cycle, zip);
        var b = Install(zip);
        var pin = session.SelectedPlayer(project);
        Assert.Null(pin.Problem);
        Assert.NotNull(session.ChangeTemplateVersion(project, pin, b));
        Assert.NotNull(session.SelectPlayer(project, pin, null));
        Assert.Null(session.OpenProject(Path.Combine(paths.Root, "templates", a.Manifest.TemplateId, "1.0.0", "Starter")).Project);
        File.AppendAllText(Manifest(classic), " ");
        Assert.NotNull(session.InstallTemplate(classic).Problem);
        File.WriteAllText(Manifest(classic), File.ReadAllText(Manifest(classic)).Replace("1.0.0", "1.1.0"));
        var update = Install(classic);
        Assert.Equal(3, session.TemplateList().Count);
        Assert.Equal(pin.Binding, NewSession().SelectedPlayer(project).Binding);
        Assert.Null(session.ChangeTemplateVersion(project, pin, update));
        var changed = session.SelectedPlayer(project);
        Assert.Equal(pin.Binding! with { Version = "1.1.0", Fingerprint = update.Fingerprint }, changed.Binding);
        Assert.NotNull(session.ChangeTemplateVersion(project, pin, a));
        Assert.Null(session.RemoveTemplate(a.Manifest.TemplateId, "1.1.0"));
        Assert.NotNull(session.PlaybackStatus(project).Problem);
        Assert.False(session.StartGame(project.Folder, "classic").Ok);
        Assert.Null(session.InstallTemplate(classic, update.Fingerprint).Problem);
        Assert.Null(session.PlaybackStatus(project).Problem);
        File.Delete(Path.Combine(project.Folder, "ked-player.json"));
        Assert.NotNull(session.PlaybackStatus(project).Problem);
        Assert.Empty(starter.Started);
    }

    [Fact]
    public void DamagedMarkerCannotBeResetByChoosingAnotherPlayerOrCopying()
    {
        var work = Create(Install(classic));
        var file = Path.Combine(work.Folder, "ked-template.required");
        var pin = session.SelectedPlayer(work).Binding;
        File.WriteAllText(file, "ked-player-selection/1");
        var broken = session.SelectedPlayer(work);
        Assert.True(broken.RequiresTemplate);
        Assert.Contains("ked-template.required", broken.Problem);
        Assert.NotNull(session.SelectPlayer(work, broken, null));
        Assert.Contains("ked-template.required", session.SaveProjectCopy(work, temp.Root, "잘못된 사본").Problem);
        Assert.False(Directory.Exists(Path.Combine(temp.Root, "잘못된 사본")));
        Assert.False(session.StartGame(work.Folder, "classic").Ok);
        Assert.NotNull(session.ReviewDistribution(work.Folder, "classic").Problem);
        Assert.Empty(starter.Started);
        File.WriteAllText(file, TemplateBinding.Protocol + Environment.NewLine);
        Assert.Equal(pin, session.SelectedPlayer(work).Binding);
    }

    [Theory]
    [InlineData("""[{"Id":"dawn","ChapterId":"gone"}]""", "gone")]
    [InlineData("""[{"Id":"dawn"}]""", "ChapterId")]
    [InlineData("""[{"Id":"dawn","ChapterId":"ch_open"},{"Id":"dawn","ChapterId":"ch_end"}]""", "중복")]
    public void CycleReportsSchedulePathAndEntryAtLaunchAndExport(string content, string issue)
    {
        var work = Create(Install(cycle));
        File.WriteAllText(Path.Combine(work.Folder, TemplateContent.Schedule), content);
        var play = session.StartGame(work.Folder, "cycle");
        Assert.False(play.Ok);
        foreach (string? problem in new[] { play.Message, session.ReviewDistribution(work.Folder, "cycle").Problem })
        {
            Assert.Contains(TemplateContent.Schedule, problem);
            Assert.Contains("dawn", problem);
            Assert.Contains(issue, problem);
        }
        Assert.Empty(starter.Started);
    }

    [Theory]
    [InlineData("classic")]
    [InlineData("cycle")]
    public void HomeAndLinePreviewDoNotGrantStoryStart(string game)
    {
        string source = game == "classic" ? classic : cycle;
        var manifest = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(Manifest(source)))!;
        var features = new System.Text.Json.Nodes.JsonArray("studioHome", "distributionHome", "display", "stand", "previewLine", "seek", "replaceText");
        if (game == "cycle") features.Add("schedule");
        manifest["features"] = features;
        File.WriteAllText(Manifest(source), manifest.ToJsonString());
        var work = Create(Install(source));
        var player = session.PlaybackStatus(work);
        Assert.Null(player.Unavailable(PlayerFeature.PreviewLine));
        Assert.Contains("이야기 직접 시작", player.StoryStartProblem(game, game));
        Assert.False(session.Play(game).Ok);
        Assert.False(session.GoToLine(work.Folder, game, "open").Ok);
        Assert.Empty(starter.Started);
        // 시험용 원고에는 화자나 장면이 없다. 검사 화면을 열 수 있는 최소 화자를 추가한다.
        string file = Path.Combine(work.Folder, "stories", game, game + ".vnproject.json");
        var manuscript = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(file))!;
        manuscript["speakers"] = System.Text.Json.Nodes.JsonNode.Parse("""[{"name":"여행자"}]""");
        File.WriteAllText(file, manuscript.ToJsonString());
        var check = session.CheckProduction(work.Folder, game);
        Assert.Null(check.Problem);
        Assert.Null(check.Report!.PlayerProblem);
        Assert.Contains("이야기 직접 시작", check.Report.StoryProblem);
        Assert.False(check.Report.ReadyToPreview);
        Assert.True(session.StartGame(work.Folder, game).Ok);
        Assert.Contains("studioHome", Assert.Single(starter.Arguments));
        session.ObservePlayer(false);
    }

    [Theory]
    [InlineData("../escape")]
    [InlineData("C:/escape")]
    [InlineData("/rooted")]
    [InlineData("player/KedPlayer.exe")]
    [InlineData("Player/KedPlayer.exe")]
    [InlineData("Player/aux")]
    [InlineData("unlisted")]
    [InlineData("Player/symlink")]
    public void BadZipNeverPublishes(string path)
    {
        string zip = Path.Combine(temp.Root, "bad.zip");
        ZipFile.CreateFromDirectory(cycle, zip);
        using (var file = ZipFile.Open(zip, ZipArchiveMode.Update))
        {
            var entry = file.CreateEntry(path);
            if (path.EndsWith("symlink")) entry.ExternalAttributes = unchecked((int)0xa1ff0000);
        }
        Assert.NotNull(session.InstallTemplate(zip).Problem);
        Assert.Empty(session.TemplateList());
        Assert.False(File.Exists(Path.Combine(paths.Root, "templates", "escape")));
    }

    [Fact]
    public void InterruptedCancelledFullDiskAndCorruptSourcesLeaveNoInstall()
    {
        string stage = temp.Sub("launcher/templates/.incoming-" + Guid.NewGuid().ToString("N"));
        string other = temp.Sub("launcher/templates/.incoming-keep");
        NewSession();
        Assert.False(Directory.Exists(stage));
        Assert.True(Directory.Exists(other));
        Assert.NotNull(session.InstallTemplate(classic, cancellation: new(true)).Problem);
        var store = new TemplateStore(paths, default) { AvailableSpace = _ => 1 };
        Assert.Throws<IOException>(() => store.Install(classic, null, default));
        File.AppendAllText(Path.Combine(classic, "Player", "UnityPlayer.dll"), "X");
        Assert.NotNull(session.InstallTemplate(classic).Problem);
        File.Delete(Path.Combine(cycle, "Notices.txt"));
        Assert.NotNull(session.InstallTemplate(cycle).Problem);
        if (!OperatingSystem.IsWindows())
        {
            File.CreateSymbolicLink(Path.Combine(cycle, "Notices.txt"), Path.Combine(classic, "Notices.txt"));
            Assert.NotNull(session.InstallTemplate(cycle).Problem);
        }
        Assert.Empty(session.TemplateList());
        Assert.Single(Directory.GetDirectories(Path.Combine(paths.Root, "templates")));
    }

    [Fact]
    public void TwoSampleCopiesAndSaveAsGetSeparateIdentities()
    {
        var installed = Install(classic);
        var a = Create(installed, "작품 A", true);
        var b = Create(installed, "작품 B", true);
        const string line = "game/story/classic/open.yarn";
        var text = File.ReadAllText(Path.Combine(b.Folder, line));
        File.WriteAllText(Path.Combine(a.Folder, line), text.Replace("안녕", "반가워"));
        var c = session.SaveProjectCopy(a, temp.Root, "작품 C").Project!;
        var pins = new[] { a, b, c }.Select(p => session.SelectedPlayer(p).Binding!).ToArray();
        Assert.Equal(3, pins.Select(p => p.ProjectId).Distinct().Count());
        Assert.Equal(3, pins.Select(p => p.TargetId).Distinct().Count());
        Assert.Equal(text, File.ReadAllText(Path.Combine(b.Folder, line)));
        Assert.Contains("반가워", File.ReadAllText(Path.Combine(c.Folder, line)));
        Assert.Equal(installed.Fingerprint, Install(classic).Fingerprint);
    }

    [Fact]
    public void SameExeDifferentInstalledDataAndOnlyDeclaredOperations()
    {
        var a = Install(classic);
        var b = Install(cycle);
        var work = Create(a);
        Assert.True(session.StartGame(work.Folder, "classic").Ok);
        Assert.NotNull(session.RemoveTemplate(a.Manifest.TemplateId, "1.0.0"));
        Assert.NotNull(session.ChangeTemplateVersion(work, session.SelectedPlayer(work), a));
        Assert.False(session.StartGame(work.Folder, "classic").Ok);
        Assert.Single(starter.Started);
        starter.ExitsAtOnce = true;
        Assert.False(session.GameRunning(work.Folder));
        var other = Create(b, "다음 날");
        Assert.False(session.Play("cycle").Ok);
        Assert.False(session.PreviewLine(other.Folder, "cycle", "open").Ok);
        Assert.False(session.GoToLine(other.Folder, "cycle", "open").Ok);
        Assert.False(session.ShowStand(other.Folder, new("a",null,null,null,null)).Ok);
        Assert.Single(starter.Started);
        Assert.True(session.StartGame(other.Folder, "cycle").Ok);
        Assert.Equal(2, starter.Started.Count);
        Assert.All(starter.Arguments, args =>
        {
            Assert.Contains("studioHome", args);
            Assert.DoesNotContain("--story", args);
        });
        Assert.Contains(a.Manifest.TemplateId, starter.Started[0].File);
        Assert.Contains(b.Manifest.TemplateId, starter.Started[1].File);
        Assert.Equal(Path.GetFileName(starter.Started[0].File), Path.GetFileName(starter.Started[1].File));
        Assert.True(session.PlayTemplateSample(a).Ok);
        Assert.Equal(other.Folder, session.Project()!.Project!.Folder);
        Assert.False(Directory.Exists(starter.Arguments.Last()[1]));
        File.AppendAllText(Path.Combine(starter.Started[1].Directory, "UnityPlayer.dll"), "X");
        Assert.False(session.StartGame(other.Folder, "cycle").Ok);
    }

    [Theory]
    [InlineData("stand", "--stand")]
    [InlineData("previewLine", "--preview-line")]
    [InlineData("seek", "--at-us")]
    [InlineData("line", "--line")]
    public void ExplicitIntentAndNoWriteToSave(string intent, string flag)
    {
        var work = Create(Install(classic));
        string file = Path.Combine(work.Folder, "save.json");
        File.WriteAllText(file, "untouched");
        var result = intent switch
        {
            "stand" => session.ShowStand(work.Folder, new("a",null,null,null,null)),
            "line" => session.GoToLine(work.Folder, "classic", "open"),
            _ => session.PreviewLine(work.Folder, "classic", "open", intent == "seek" ? 123 : null)
        };
        Assert.True(result.Ok, result.Message);
        var args = Assert.Single(starter.Arguments);
        Assert.Contains(intent, args);
        Assert.Contains(flag, args);
        Assert.DoesNotContain("--story", args);
        Assert.Equal("untouched", File.ReadAllText(file));
        session.ObservePlayer(false);
    }

    [Fact]
    public async Task HomeThenPreviewThenEditRequiresRealTicketPidLockAndRevision()
    {
        TemplateFixture.EnableEditor(classic);
        Fake.Release(temp.Root, Fake.Tool, "0.4.0", withHash: true);
        await session.RefreshAsync(default);
        Assert.True((await session.InstallAsync(Fake.Tool, null, default)).Ok);
        var project = Create(Install(classic));
        string root = project.Folder;
        const string yarn = "game/story/classic/open.yarn";
        const string manuscript = "stories/classic/story/sf_a.vnstory.json";
        Directory.CreateDirectory(Path.Combine(root, "stories/classic/exported"));
        File.Copy(Path.Combine(root, "game/story/classic/open.progression.json"),
            Path.Combine(root, "stories/classic/exported/open.progression.json"));
        Directory.CreateDirectory(Path.Combine(root, "stories/classic/staging"));
        var editor = session.OpenDialogue(project, session.SelectedPlayer(project)).Document!;
        var sync = new StorySync(root, "classic");
        Assert.True(session.StartGame(root, "classic").Ok);
        var ticket = starter.StudioTicket!.Split(':');
        string path = OperatingSystem.IsWindows() ? root.ToUpperInvariant() : root;
        var home = new DisplayReport(2, ticket[1], CastingFile.Hash(System.Text.Encoding.UTF8.GetBytes(path)).ToUpperInvariant(),
            ticket[2], 1, null, null, "home", false, 0, null, 1234);
        using var locked = File.Open(Path.Combine(root, "player.lock"), FileMode.Create, FileAccess.Write, FileShare.None);
        using var client = new System.Net.Sockets.TcpClient();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var token = timeout.Token;
        await client.ConnectAsync(System.Net.IPAddress.Loopback, int.Parse(ticket[0]), token);
        using var stream = client.GetStream();
        async Task<string> Send(DisplayReport display)
        {
            byte[] body = JsonSerializer.SerializeToUtf8Bytes(display, JsonSerializerOptions.Web);
            byte[] size = [(byte)(body.Length >> 8), (byte)body.Length];
            await stream.WriteAsync(size, token);
            await stream.WriteAsync(body, token);
            await stream.ReadExactlyAsync(size, token);
            var result = new byte[size[0] * 256 + size[1]];
            await stream.ReadExactlyAsync(result, token);
            return System.Text.Encoding.UTF8.GetString(result);
        }
        await Send(home with { Pid = 1235 });
        Assert.False(session.PreviewLine(root, "classic", "open").Ok);
        Assert.False(session.InspectDialogue(editor).CanPreview);
        var pending = new DialogueResult("dialogue", editor.Revision, "pending");
        await Send(home with { Design = pending with { State = "displayed" } });
        Assert.Null(session.DialogueStatus(editor));
        await Send(home with { Design = pending });
        Assert.True(session.InspectDialogue(editor).CanPreview);
        Assert.Equal(pending, session.DialogueStatus(editor));
        Assert.Contains("홈 표시 확인", session.PositionLabel(GameState.Running).Label);
        Assert.Equal(GameState.Running, session.EnterGame().State);
        Assert.Single(starter.Started);
        var sent = session.PreviewDialogue(editor);
        Assert.True(sent.Ok, sent.Message);
        Assert.False(session.PreviewDialogue(editor).Ok);
        Assert.False(session.PreviewLine(root, "classic", "open").Ok);
        string file = Path.Combine(root, "player-request.json");
        using var doc = JsonDocument.Parse(File.ReadAllBytes(file));
        Assert.Equal("previewLine", doc.RootElement.GetProperty("kedLaunch").GetString());
        var preview = home with { Revision = 2, Story = "classic", Mode = "preview", Line = "line:open", Editable = true,
            Request = doc.RootElement.GetProperty("studioRequest").GetString() };
        await Send(preview with { Request = ticket[2] });
        Assert.Null(session.CurrentReading()!.Line);
        await Send(preview);
        var current = session.CurrentReading(true)!;
        Assert.Equal("open", current.Line);
        var scene = JsonSerializer.Deserialize<SceneFrame>(
            File.ReadAllBytes(Path.Combine(TemplateFixture.Dialogue, "scene.json")), PlayerTemplate.Json)!;
        await Send(preview with { Scene = scene });
        var live = session.InspectScene()!.Live!;
        Assert.Equal(3, live.Stats["호감"]);
        Assert.True(live.Conditions["편지"]);
        Assert.Equal("main", Assert.Single(live.Slots).Place);
        Assert.Equal(1.2, live.Camera!.Zoom);
        await Send(preview with { Scene = scene with { Sequence = 1, Background = "stale" } });
        Assert.Equal("bazaar_street_day", session.InspectScene()!.Live!.Background);
        var reject = new DialogueResult("dialogue", editor.Revision, "rejected", "bottom", "범위 오류");
        await Send(preview with { Design = reject, Pid = 1 });
        await Send(preview with { Design = reject with { Digest = new string('1', 64) } });
        Assert.Null(session.DialogueStatus(editor));
        await Send(preview with { Design = reject });
        Assert.Equal(reject, session.DialogueStatus(editor));
        Assert.Contains("범위 오류", session.CheckDistribution(root, "classic", false).Problem);
        Assert.Contains("범위 오류", NewSession().CheckDistribution(root, "classic", false).Problem);
        await Send(preview with { Design = new("dialogue", editor.Revision, "displayed") });
        Assert.Equal("displayed", session.DialogueStatus(editor)!.State);
        Assert.Equal("line:open", session.InspectDialogue(editor).Line);
        Assert.False(session.PreviewDialogue(editor).Ok);
        editor.Draft.Change(new(Bottom: 104));
        Assert.True(editor.Draft.Dirty);
        Assert.Equal("displayed", session.DialogueStatus(editor)!.State);
        Assert.Contains("저장", session.CheckInGame(editor).Note);
        Assert.Null(session.SaveDialogue(editor));
        await Send(preview with { Design = pending with { State = "displayed" } });
        Assert.Null(session.DialogueStatus(editor));
        var displayed = new DialogueResult("dialogue", editor.Revision, "displayed");
        await Send(preview with { Design = displayed });
        Assert.Equal(displayed, session.DialogueStatus(editor));
        await Send(preview with { Design = displayed with { State = "pending" } });
        Assert.Equal("pending", session.DialogueStatus(editor)!.State);
        await Send(preview);
        Assert.Null(session.DialogueStatus(editor));
        Assert.Null(session.TryDisplayText(current, "화면만 변경"));
        Assert.Contains("문구 확인 중", session.PositionLabel(GameState.Running).Label);
        Assert.Contains("text", await Send(preview));
        await Send(preview with { Edit = 1, Result = "applied" });
        Assert.Contains("원고 미저장", session.CurrentReading()!.Message);
        var position = session.PositionLabel(GameState.Running);
        Assert.True(position.Available);
        Assert.Contains("line:open", position.Label);
        Assert.Contains("화면에만 반영됨 · 원고 미저장", position.Label);
        await Send(preview with { Revision = 1 });
        Assert.Equal(2, session.CurrentReading()!.Revision);
        Assert.DoesNotContain("화면만 변경", File.ReadAllText(Path.Combine(root, yarn)));

        // Director와 합성 도구만 대역으로 둔다. 실제 원고 교체·합성 확인·재요청·배포를 잇는다.
        var saved = sync.Save("open", "저장한 대사", null,
            copy => File.WriteAllText(Path.Combine(copy, manuscript), """{"nodes":[{"text":"저장한 대사"}]}"""),
            copy =>
            {
                string output = Path.Combine(copy, yarn);
                File.WriteAllText(output, File.ReadAllText(output).Replace("안녕", "저장한 대사"));
                return new([], null, []);
            });
        Assert.True(saved.Saved);
        Assert.Null(session.CurrentReading(true)!.Line);
        Assert.True(session.PreviewLine(root, "classic", "open").Ok);
        using var updated = JsonDocument.Parse(File.ReadAllBytes(file));
        string? request = updated.RootElement.GetProperty("studioRequest").GetString();
        Assert.NotEqual(preview.Request, request);
        await Send(preview);
        Assert.Null(session.CurrentReading()!.Line);
        await Send(preview with { Revision = 3, Request = request });
        Assert.Equal("open", session.CurrentReading(true)!.Line);
        Assert.Single(starter.Started);
        session.Workspace = true;
        Assert.Contains("바뀌었습니다", await session.LocateStage(current));
        Assert.Contains("연출 열기 요청", await session.LocateStage(session.CurrentReading(true)!));
        Assert.Equal(new[] { "--line", "open" }, starter.Arguments.Last().Skip(1));
        session.ObservePlayer(true);
        var wire = new Ked.Workspace.WorkspaceWire(starter.EditorSession!, ToolsFile.StagerRole, starter.Arguments.Last()[0]);
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var received = new List<(string, string?, long)>();
        var server = wire.Serve(["hello", "locate", "follow"], call =>
        {
            received.Add((call.Command, call.Value, call.Revision));
            return Task.FromResult("completed");
        }, stop.Token);
        try
        {
            session.FollowPlayer = false;
            Assert.Null(await session.FollowPlayerLine());
            Assert.Empty(received);
            session.FollowPlayer = true;
            Assert.Null(await session.FollowPlayerLine());
            Assert.Null(await session.FollowPlayerLine());
            Assert.Equal(("follow", "open", 3L), Assert.Single(received));
            Assert.Contains("연출 이동 확인", await session.LocateStage(session.CurrentReading(true)!));
            Assert.Equal(("locate", "open", 3L), received.Last());
            await Send(preview with { Revision = 4, Request = request });
            Assert.Null(await session.FollowPlayerLine());
            Assert.Equal(("follow", "open", 4L), received.Last());
        }
        finally { stop.Cancel(); await server; }
        var review = session.CheckDistribution(root, "classic", false).Review!;
        var exported = session.ExportDistribution(review, temp.Root, "원고 변경본");
        Assert.Null(exported.Problem);
        using var zip = ZipFile.OpenRead(exported.File!);
        using var reader = new StreamReader(zip.Entries.Single(e => e.FullName.EndsWith(yarn)).Open());
        Assert.Contains("저장한 대사", await reader.ReadToEndAsync(token));
        await Send(preview with { Design = displayed });
        Assert.Null(session.DialogueStatus(editor));
        await Send(preview with { Revision = 4, Request = request, Design = displayed });
        Assert.Equal(displayed, session.DialogueStatus(editor));
        var stage = new Ked.Workspace.WorkspaceWire(starter.EditorSession! + "-play", "stagePreview", starter.Arguments.Last()[0]);
        Assert.Equal("failed", (await stage.Send(stage.Create("preview", "missing", 1)))?.Result);
        Assert.Equal("sent", (await stage.Send(stage.Create("preview", "open", 2)))?.Result);
        Assert.Equal("rejected", (await stage.Send(stage.Create("preview", "open", 2)))?.Result);
        using var fromStage = JsonDocument.Parse(File.ReadAllBytes(file));
        string? next = fromStage.RootElement.GetProperty("studioRequest").GetString();
        Assert.NotEqual(request, next);
        Assert.Equal("line:open", fromStage.RootElement.GetProperty("previewLine").GetString());
        await Send(preview with { Revision = 5, Request = next });
        Assert.Equal("open", session.CurrentReading(true)!.Line);
        session.StopWorkspaceSave();
        starter.ExitsAtOnce = true;
        Assert.Equal(GameState.Unknown, session.InspectGame(root));
        Assert.Null(session.DialogueStatus(editor));
        Assert.False(File.Exists(file));
    }

    [Theory]
    [InlineData("classic")]
    [InlineData("cycle")]
    public void V01DistributionOpensHomeV02PreservesSaveIdentityAcrossEditions(string game)
    {
        var installed = Install(game == "cycle" ? cycle : classic);
        var project = Create(installed);
        string root = project.Folder;
        var pin = session.SelectedPlayer(project).Binding!;
        File.WriteAllText(Path.Combine(root, "player-request.json"), "private");
        File.WriteAllText(Path.Combine(root, "save.json"), "private");
        var images = Directory.CreateDirectory(Path.Combine(root, "game/theme/images"));
        File.WriteAllBytes(Path.Combine(images.FullName, "box.png"), Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII="));
        var (review, problem) = session.ReviewDistribution(root, game);
        Assert.Null(problem);
        var editions = new HashSet<string>();
        foreach (var title in new[] { "첫 배포", "두 번째" })
        {
            var zip = session.ExportDistribution(review!, temp.Root, title);
            Assert.Null(zip.Problem);
            string moved = temp.Sub("옮긴 " + title);
            ZipFile.ExtractToDirectory(zip.File!, moved);
            var start = GameStart.Prepare(moved);
            Assert.Contains("distributionHome", start.ArgumentList);
            Assert.DoesNotContain("--story", start.ArgumentList);
            Assert.Contains(pin.ProjectId, start.ArgumentList);
            Assert.Contains(pin.TargetId, start.ArgumentList);
            Assert.Equal("1", start.Environment[GameStart.SkipRegistration]);
            Assert.False(start.Environment.ContainsKey("KED_STUDIO_READING"));
            Assert.Equal(game, File.ReadAllText(Path.Combine(start.WorkingDirectory, "KedPlayer_Data/globalgamemanagers")));
            Assert.True(File.Exists(Path.Combine(moved, "Notices.txt")));
            string content = start.ArgumentList[1];
            Assert.True(editions.Add(Path.GetFileName(content)));
            Assert.True(File.Exists(Path.Combine(content, "game/theme/images/box.png")));
            Assert.DoesNotContain(temp.Root, File.ReadAllText(Path.Combine(moved, "start.json")));
            Assert.Equal(start.ArgumentList.ToArray(), GameStart.Prepare(moved).ArgumentList.ToArray());
            if (game == "cycle")
            {
                Assert.True(File.Exists(Path.Combine(content, "game/cycle/schedule.json")));
                Assert.Equal(2, Directory.GetFiles(content, "*.progression.json", SearchOption.AllDirectories).Length);
            }
            string meta = Path.Combine(moved, GameStart.FileName);
            File.WriteAllText(meta, File.ReadAllText(meta).Replace(pin.TargetId, pin.ProjectId));
            Assert.Throws<InvalidDataException>(() => GameStart.Prepare(moved));
            Assert.DoesNotContain(Directory.GetFiles(moved, "*", SearchOption.AllDirectories),
                file => Path.GetFileName(file) is "ked-player.json" or "player-request.json" or "save.json" or
                    "ked-template.json" || file.Contains(".vnproject.") || file.Contains(".vnstory."));
        }
        byte[] previous = File.ReadAllBytes(Path.Combine(temp.Root, "첫 배포.zip"));
        File.AppendAllText(Path.Combine(root, "game/story", game, "open.yarn"), "\n");
        Assert.NotNull(session.ExportDistribution(review!, temp.Root, "변경됨").Problem);
        Assert.False(File.Exists(Path.Combine(temp.Root, "변경됨.zip")));
        Assert.NotNull(session.ExportDistribution(review!, temp.Root, "첫 배포").Problem);
        Assert.Equal(previous, File.ReadAllBytes(Path.Combine(temp.Root, "첫 배포.zip")));
        if (game == "cycle")
        {
            File.Delete(Path.Combine(root, "game/story/cycle/end.progression.json"));
            Assert.NotNull(session.ReviewDistribution(root, game).Problem);
            Assert.False(session.StartGame(root, game).Ok);
        }
    }
}
