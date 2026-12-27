using Kl.Core;

// Run from the launcher root with the R03 handoff packages and published KedStart.
using System.Diagnostics;
using System.Text.Json;
using St.Cli;
if (args.Any(arg => arg is not ("--player" or "--keep"))) throw new ArgumentException("Use --player or --keep");
bool runPlayer = args.Contains("--player");
var failures = 0;
foreach (var kind in new[] { "classic", "cycle" })
{
    string tmp = Directory.CreateDirectory(Path.Combine("artifacts", "L09-" + Guid.NewGuid().ToString("N"))).FullName;
    try
    {
        var id = "ked-template-" + kind;
        const string sub = "R03";
        var dir = Path.GetFullPath($"../{id}/Builds/{sub}/templates/{id}/0.7.2");
        var paths = new LauncherPaths(Path.Combine(tmp, "launcher"));
        var feed = Directory.CreateDirectory(Path.Combine(paths.Root, "template-feed", id, "v0.7.2")).FullName;
        foreach (var source in Directory.GetFiles(dir)) File.Copy(source, Path.Combine(feed, Path.GetFileName(source)));
        var session = new LauncherSession(paths, new ToolsFile("test", ["writer", "stager", "assets"], Roles: new Dictionary<string, string> { { "writer", "writer" }, { "stager", "stager" }, { "assets", "assets" } }), new FolderReleaseSource(tmp),
            new SystemProcessStarter(), LauncherSession.DevelopmentVersion);
        var result = await session.AddTemplateAsync(id, default);
        var game = result.Package ?? throw new Exception(result.Problem);
        Console.WriteLine($"{kind}: installed {game.Fingerprint}");
        var export = Directory.CreateDirectory(Path.Combine(paths.Root, "export"));
        File.Copy("artifacts/R03/export/KedStart.exe", Path.Combine(export.FullName, "KedStart.exe"));
        HashSet<string> ids = new();
        HashSet<string> images = new();
        foreach (bool sample in new[] { false, true })
        {
            var owner = session.CreateUserTemplate(game, sample ? "여백 B" : "여백 A");
            var transfer = session.BeginEdit(kind, owner);
            var editor = Kte.Core.EditSession.Open(Path.Combine(transfer.Folder, "session.json"));
            var image = Kte.Core.DialoguePicture.Read(Path.Combine(dir, "template/Starter/assets/backgrounds",
                kind == "classic" ? sample ? "booth.png" : "cover.png" : sample ? "harbor.png" : "library.png"));
            if (!images.Add(image.Hash)) throw new Exception("duplicate image");
            int bottom = sample ? 175 : 112;
            editor.Draft.Change(editor.Draft.Current with { Bottom = bottom, Image = image });
            if (editor.Save() is { } saveError) throw new Exception(saveError);
            Console.WriteLine(session.CompleteEdit(transfer, 0));
            var release = session.PublishTemplate(owner);
            var read = session.CreateTemplateProject(game, tmp, sample ? "견본 사본" : "새 프로젝트", sample, release);
            void CheckLayout(string root)
            {
                var values = DialogueData.Read(root, game.Dialogue!).Values;
                if (values.Bottom != bottom || values.Image?.Hash != image.Hash) throw new Exception("layout");
                Console.WriteLine($"layout {bottom} {image.Hash}");
            }
            var project = read.Project ?? throw new Exception(read.Problem);
            CheckLayout(project.Folder);
            var opened = session.OpenProject(project.Folder);
            var p = opened.Project ?? throw new Exception(opened.Problem);
            var spec = session.DescribeWorkbench(p.Folder, Path.Combine(tmp, "settings.json"));
            if (!spec.OpenHome || spec.Player == null || spec.ProjectId != p.ProjectId) throw new Exception(spec.Problem);
            string ticketFile = Path.Combine(tmp, spec.Id + ".json");
            File.WriteAllBytes(ticketFile, System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(spec, Ked.Workbench.Wire.Json));
            var received = Ked.Workbench.Start.Read(ticketFile, Ked.Workbench.Binary.Capture(ticketFile).Hash);
            Console.WriteLine($"v{received.Version} {received.Player!.Hash} tools={received.Tools.Length} {string.Join(",", received.Features)}");
            if (!ids.Add(p.ProjectId) || p.Template.Fingerprint != game.Fingerprint || p.Story?.HasGame != true || p.Story.Manuscript == null || session.SelectedPlayer(p).Problem != null) throw new Exception("bad project");
            var story = Vn.Authoring.Serialization.KedProject.Require(p.Story.Manuscript);
            var cli = Path.GetFullPath("../ked-story-tools/artifacts/R03/cli/st.exe");
            File.WriteAllText(Path.Combine(tmp, "st.txt"), cli);
            var composer = new Vn.Authoring.Composing.StComposer(new Vn.Authoring.Composing.StOutside(tmp));
            var model = Vn.Authoring.Serialization.ProjectStore.Load(story.Manifest).Project;
            var record = Path.Combine(story.StagingFolder, ".composed.json");
            using (var saved = JsonDocument.Parse(File.ReadAllBytes(record)))
            {
                var files = saved.RootElement.GetProperty("files");
                var originals = Directory.GetFiles(story.GameFolder, "*.yarn");
                if (files.EnumerateObject().Count() != originals.Length ||
                    originals.Any(f => files.GetProperty(Path.GetFileName(f)).GetString() != CastingFile.Hash(File.ReadAllBytes(f))))
                    throw new Exception("seed hashes");
                Console.WriteLine($"seed {kind} sample={sample} count={originals.Length}");
            }
            var donor = session.CreateTemplateProject(game, tmp, sample ? "자료 B" : "자료 A", false).Project!;
            string Add(string source, string relative)
            {
                var target = Path.Combine(donor.Folder, relative);
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(Path.Combine(dir, "template/Starter/assets", source), target);
                return relative;
            }
            var day = Add(kind == "classic" ? "backgrounds/booth.png" : "backgrounds/library.png", "assets/backgrounds/School/Room.PNG");
            var night = Add(kind == "classic" ? "backgrounds/evening.png" : "backgrounds/harbor.png", "assets/backgrounds/Night/Room.png");
            var sound = Add(kind == "classic" ? "audio/mic.wav" : "audio/page.wav", "assets/audio/효과/Bell.WAV");
            var face = Add("backgrounds/" + (kind == "classic" ? "cover" : "cafe") + ".png", "assets/portraits/Mina/a/01.png");
            var summer = Add(kind == "classic" ? "audio/tune.wav" : "audio/tide.wav", "assets/audio/Summer.wav");
            var popup = Add("backgrounds/" + (kind == "classic" ? "cover" : "cafe") + ".png", "assets/popups/school/room.png");
            var emoji = Add("backgrounds/" + (kind == "classic" ? "cover" : "cafe") + ".png", "assets/emojis/red/heart.png");
            var panel = Add("backgrounds/" + (kind == "classic" ? "cover" : "cafe") + ".png", "assets/cutin-panels/전투/flash.png");
            var discovered = session.ProjectContents(donor.Folder);
            if (discovered.Problems.Any()) throw new Exception(string.Join(", ", discovered.Problems));
            foreach (var path in new[] { day, night, sound, face, summer, popup, emoji, panel })
            {
                var unit = discovered.Items.Single(u => u.Target == (path == face ? "assets/portraits/Mina" : path));
                LibraryResult applied;
                if (sample) applied = session.CopyProjectContent(donor.Folder, p.Folder, unit);
                else
                {
                    var savedItem = session.StoreContent(donor.Folder, unit);
                    if (savedItem.Problem != null) throw new Exception(savedItem.Problem);
                    applied = session.ApplyContent(p.Folder, savedItem.Item!);
                }
                if (applied.Problem != null) throw new Exception(applied.Problem);
                if (!File.ReadAllBytes(Path.Combine(donor.Folder, path)).SequenceEqual(File.ReadAllBytes(Path.Combine(p.Folder, path))))
                    throw new Exception(path);
            }
            Console.WriteLine($"8 files copied sample={sample}");
            var stage = Directory.GetFiles(story.StagingFolder, "*.yarn").First(f => File.ReadAllText(f).Contains("<<at in bg_spawn"));
            var stageText = File.ReadAllText(stage);
            File.WriteAllText(stage, stageText.Insert(stageText.IndexOf("<<at in bg_spawn", StringComparison.Ordinal),
                "<<at in bg_spawn r03 school/room stage00>>\n<<at in bg_sprite r03 night/room>>\n<<at in bgm summer 0.5s>>\n<<at in sfx 효과/bell>>\n<<at in slot r03slot stage00 14>>\n<<at in cast r03slot mina a 1>>\n"));
            Compose(story.StagingFolder);
            var playback = Path.Combine(story.GameFolder, Path.GetFileName(stage));
            var original = File.ReadAllBytes(playback);
            File.AppendAllText(playback, "\n// external edit");
            var changed = File.ReadAllBytes(playback);
            if (StCli.Run(["compose", story.StagingFolder, "--json"], TextWriter.Null, TextWriter.Null) == 0 ||
                !File.ReadAllBytes(playback).SequenceEqual(changed)) throw new Exception("overwrite protection");
            File.WriteAllBytes(playback, original);
            Console.WriteLine("first edit and overwrite protection OK");
            var node = model.StartNodeId!;
            var text = Vn.Authoring.Rendering.WorkingDialoguePreview.ScenarioText(model, node);

            var marker = "검증" + p.ProjectId;
            var edited = text.Insert(text.IndexOfAny(['\r', '\n']) is int end && end >= 0 ? end : text.Length, " " + marker);
            if (!new Vn.Authoring.Editing.ProjectEditor(model).ApplyScenarioText(node, edited).Applied) throw new Exception("edit");
            Vn.Authoring.Serialization.DirectorSave.Save(story.Manifest, model, story.ProjectHash, composer: composer);
            Compose(story.StagingFolder);
            if (session.OpenProject(p.Folder).Project?.ProjectId != p.ProjectId) throw new Exception("reopen");
            var reloaded = Vn.Authoring.Serialization.ProjectStore.Load(story.Manifest).Project;
            if (!Vn.Authoring.Rendering.WorkingDialoguePreview.ScenarioText(reloaded, node).Contains(marker)) throw new Exception("saved manuscript");
            if (!Directory.GetFiles(story.GameFolder, "*.yarn").Any(f => File.ReadAllText(f).Contains(marker))) throw new Exception("generated script");
            Console.WriteLine("Edit propagated " + marker);
            string absDay = Path.Combine(p.Folder, day);
            File.Move(absDay, absDay + ".hold");
            if (session.CheckDistribution(p.Folder, false).Missing.Length == 0) throw new Exception("missing file accepted");
            File.Move(absDay + ".hold", absDay);
            string duplicate = Path.Combine(p.Folder, "assets/portraits/Mina/a/1.png");
            File.Copy(Path.Combine(p.Folder, face), duplicate);
            if (session.CheckDistribution(p.Folder, false).Problem is not { } conflict ||
                !conflict.Contains("1.png") || !conflict.Contains("01.png")) throw new Exception("duplicate face accepted");
            File.Delete(duplicate);
            string staged = File.ReadAllText(stage);
            File.WriteAllText(stage, staged.Replace("효과/bell", "audio/효과/bell"));
            Compose(story.StagingFolder);
            if (session.CheckDistribution(p.Folder, false).Problem is not { } prefix || !prefix.Contains("audio/효과/bell"))
                throw new Exception("legacy prefix accepted");
            File.WriteAllText(stage, staged);
            Compose(story.StagingFolder);
            Console.WriteLine("missing, collision, legacy prefix blocked");
            var check = session.CheckDistribution(p.Folder, false);
            if (check.Review == null) { Console.WriteLine($"{kind} sample={sample} BLOCKED {check.Problem}"); failures++; continue; }
            if (!check.Review.Content.Contains("game/script/index.json") || check.Review.Content.Any(f => f.StartsWith("story/"))) throw new Exception("bad coverage");
            var zip = session.ExportDistribution(check.Review.ConfirmTerms(), tmp, p.Name);
            if (zip.Problem != null) throw new Exception(zip.Problem);
            var unpack = Path.Combine(tmp, "배포 확인 " + p.ProjectId);
            System.IO.Compression.ZipFile.ExtractToDirectory(zip.File!, unpack);
            var launch = GameStart.Prepare(unpack);
            var content = launch.ArgumentList[1];
            if (launch.ArgumentList[3] != "distributionHome" || Directory.Exists(Path.Combine(content, "story")) ||
                Directory.Exists(Path.Combine(content, ".ked")) ||
                !Directory.GetFiles(Path.Combine(content, "game", "script"), "*.yarn").Any(f => File.ReadAllText(f).Contains(marker)))
                throw new Exception("package contents");
            CheckLayout(content);
            foreach (var relative in new[] { day, night, sound, face, summer, "game/template-assets.json" })
                if (!File.ReadAllBytes(Path.Combine(p.Folder, relative)).SequenceEqual(File.ReadAllBytes(Path.Combine(content, relative))))
                    throw new Exception(relative);
            Console.WriteLine($"ZIP checked {id} {sample}: {new FileInfo(zip.File!).Length}");
            Console.WriteLine($"{kind} sample={sample} review chapters: {check.Review.Episodes} episodes, {check.Review.Lines} lines");
            if (runPlayer) await RunStart(unpack, p.Name, launch.FileName);
            if (!sample)
            {
                var reset = session.BeginEdit(kind, owner);
                var restored = Kte.Core.EditSession.Open(Path.Combine(reset.Folder, "session.json"));
                restored.Draft.Change(new());
                if (restored.Save() is { } issue) throw new Exception(issue);
                session.CompleteEdit(reset, 0);
                var clean = session.PublishTemplate(owner);
                var resetProject = session.CreateTemplateProject(game, tmp, "원본 복원", release: clean).Project!;
                var defaults = DialogueData.Read(resetProject.Folder, game.Dialogue!).Values;
                if (defaults.Image != null || defaults.Bottom != null) throw new Exception("reset");
                CheckLayout(p.Folder);
            }
        }
        if (session.RemoveTemplate(id, "0.7.2") is { } error) throw new Exception(error);
        var current = session.Project()!.Project!;
        if (session.SelectedPlayer(current).Problem == null || !File.Exists(current.Story!.Manuscript)) throw new Exception("remove");
        var repair = await session.RestoreBundledAsync(current.Template, default);
        if (repair.Package == null || session.SelectedPlayer(current).Problem != null) throw new Exception(repair.Problem);
        Console.WriteLine($"{kind}: restore OK");
    }
    catch (Exception e) { Console.WriteLine(kind + " " + e); failures++; }
    finally
    {
        if (args.Contains("--keep")) Console.WriteLine(tmp);
        else Directory.Delete(tmp, recursive: true);
    }
}
return failures;

static void Compose(string stage)
{
    using var error = new StringWriter();
    if (StCli.Run(["compose", stage, "--json"], TextWriter.Null, error) != 0)
        throw new InvalidDataException(error.ToString());
}

static async Task RunStart(string folder, string name, string player)
{
    var launch = new ProcessStartInfo(Path.Combine(folder, name + ".exe"))
    {
        WorkingDirectory = folder, UseShellExecute = false, Environment = { ["KED_VERIFY_LAUNCH"] = "1" }
    };
    using var start = Process.Start(launch)!;
    if (!start.WaitForExit(15000) || start.ExitCode != 0) throw new Exception("KedStart");
    for (int i = 0; i < 100; i++)
    {
        await Task.Delay(250);
        foreach (var child in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(player)))
        using (child)
        {
            if (child.HasExited || child.MainModule?.FileName != player || child.MainWindowHandle == IntPtr.Zero) continue;
            await Task.Delay(5000);
            if (child.HasExited || !child.Responding) throw new Exception("Player startup");
            Console.WriteLine($"KedStart exit=0 Player responding {child.Id} {child.MainWindowTitle}");
            string childTitle = child.MainWindowTitle;
            child.CloseMainWindow();
            if (!child.WaitForExit(10000)) child.Kill();
            child.WaitForExit();
            var log = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                "AppData/LocalLow/Ked", childTitle, "Player.log");
            var trace = File.ReadAllText(log);
            if (!trace.Contains(folder.Replace('\\', '/')) || !trace.Contains("KED_TITLE_READY") || trace.Contains("KED_START_REJECTED"))
                throw new Exception("Player title log " + log);
            File.WriteAllText(folder + ".log", trace);
            Console.WriteLine("KED_TITLE_READY");
            return;
        }
    }
    throw new Exception($"Player not found: {player}");
}
