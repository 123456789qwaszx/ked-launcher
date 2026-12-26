using Kl.Core;

// Run from the launcher root. This optional check requires the sibling builds documented in L09-7.
if (args.Any(arg => arg != "--player")) throw new ArgumentException("Only --player is supported");
bool runPlayer = args.Contains("--player");
var failures = 0;
foreach (var kind in new[] { "classic", "cycle" })
{
    string tmp = Directory.CreateDirectory(Path.Combine("artifacts", "L09-" + Guid.NewGuid().ToString("N"))).FullName;
    try
    {
        var id = "ked-template-" + kind;
        var sub = kind == "classic" ? "L08-final" : "L08";
        var dir = Path.GetFullPath($"../{id}/Builds/{sub}/templates/{id}/0.7.2");
        var paths = new LauncherPaths(Path.Combine(tmp, "launcher"));
        var feed = Directory.CreateDirectory(Path.Combine(paths.Root, "template-feed", id, "v0.7.2")).FullName;
        foreach (var source in Directory.GetFiles(dir)) File.Copy(source, Path.Combine(feed, Path.GetFileName(source)));
        var session = new LauncherSession(paths, new ToolsFile("test", ["writer", "stager", "assets"], Roles: new Dictionary<string, string> { { "writer", "writer" }, { "stager", "stager" }, { "assets", "assets" } }), new FolderReleaseSource(tmp),
            new SystemProcessStarter(), LauncherSession.DevelopmentVersion);
        var result = await session.AddTemplateAsync(id, default);
        var game = result.Package ?? throw new Exception(result.Problem);
        Console.WriteLine($"{kind}: installed {game.Fingerprint}");
        HashSet<string> ids = new();
        foreach (bool sample in new[] { false, true })
        {
            var read = session.CreateTemplateProject(game, tmp, sample ? "견본 사본" : "새 프로젝트", sample);
            var project = read.Project ?? throw new Exception(read.Problem);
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
            var cli = Path.GetFullPath("../ked-story-tools/src/St.Cli/bin/Debug/net10.0/st.exe");
            File.WriteAllText(Path.Combine(tmp, "st.txt"), cli);
            var composer = new Vn.Authoring.Composing.StComposer(new Vn.Authoring.Composing.StOutside(tmp));
            var model = Vn.Authoring.Serialization.ProjectStore.Load(story.Manifest).Project;
            Vn.Authoring.Serialization.DirectorSave.Save(story.Manifest, model, story.ProjectHash, composer: composer);
            story = Vn.Authoring.Serialization.KedProject.Require(p.Story.Manuscript);
            model = Vn.Authoring.Serialization.ProjectStore.Load(story.Manifest).Project;
            var node = model.StartNodeId!;
            var text = Vn.Authoring.Rendering.WorkingDialoguePreview.ScenarioText(model, node);

            var marker = "검증" + p.ProjectId;
            var edited = text.Insert(text.IndexOfAny(['\r', '\n']) is int end && end >= 0 ? end : text.Length, " " + marker);
            if (!new Vn.Authoring.Editing.ProjectEditor(model).ApplyScenarioText(node, edited).Applied) throw new Exception("edit");
            Vn.Authoring.Serialization.DirectorSave.Save(story.Manifest, model, story.ProjectHash, composer: composer);
            var ps = new System.Diagnostics.ProcessStartInfo(cli) { UseShellExecute = false, ArgumentList = { "compose", story.StagingFolder, "--json", "--utf8" } };
            using var proc = System.Diagnostics.Process.Start(ps)!;
            await proc.WaitForExitAsync();
            if (proc.ExitCode != 0) throw new Exception("compose");
            if (session.OpenProject(p.Folder).Project?.ProjectId != p.ProjectId) throw new Exception("reopen");
            var reloaded = Vn.Authoring.Serialization.ProjectStore.Load(story.Manifest).Project;
            if (!Vn.Authoring.Rendering.WorkingDialoguePreview.ScenarioText(reloaded, node).Contains(marker)) throw new Exception("saved manuscript");
            if (!Directory.GetFiles(story.GameFolder, "*.yarn").Any(f => File.ReadAllText(f).Contains(marker))) throw new Exception("generated script");
            Console.WriteLine("Edit propagated " + marker);
            var export = Directory.CreateDirectory(Path.Combine(paths.Root, "export"));
            File.Copy(Path.GetFullPath("src/Kl.Start/bin/Release/net10.0/KedStart.exe"), Path.Combine(export.FullName, "KedStart.exe"), true);
            var check = session.CheckDistribution(p.Folder, false);
            if (check.Review == null) { Console.WriteLine($"{kind} sample={sample} BLOCKED {check.Problem}"); failures++; continue; }
            if (!check.Review.Content.Contains("game/script/index.json") || check.Review.Content.Any(f => f.StartsWith("story/"))) throw new Exception("bad coverage");
            var zip = session.ExportDistribution(check.Review, tmp, p.Name);
            if (zip.Problem != null) throw new Exception(zip.Problem);
            var unpack = Path.Combine(tmp, "배포 확인 " + p.ProjectId);
            System.IO.Compression.ZipFile.ExtractToDirectory(zip.File!, unpack);
            var launch = GameStart.Prepare(unpack);
            var content = launch.ArgumentList[1];
            if (launch.ArgumentList[3] != "distributionHome" || Directory.Exists(Path.Combine(content, "story")) ||
                Directory.Exists(Path.Combine(content, ".ked")) ||
                !Directory.GetFiles(Path.Combine(content, "game", "script"), "*.yarn").Any(f => File.ReadAllText(f).Contains(marker)))
                throw new Exception("package contents");
            Console.WriteLine($"ZIP checked {id} {sample}: {new FileInfo(zip.File!).Length}");
            Console.WriteLine($"{kind} sample={sample} review chapters: {check.Review.Episodes} episodes, {check.Review.Lines} lines");
            if (runPlayer && sample && !await VerifyTitle(launch, kind)) failures++;
        }
        if (session.RemoveTemplate(id, "0.7.2") is { } error) throw new Exception(error);
        var current = session.Project()!.Project!;
        if (session.SelectedPlayer(current).Problem == null || !File.Exists(current.Story!.Manuscript)) throw new Exception("remove");
        var repair = await session.RestoreBundledAsync(current.Template, default);
        if (repair.Package == null || session.SelectedPlayer(current).Problem != null) throw new Exception(repair.Problem);
        Console.WriteLine($"{kind}: restore OK");
    }
    catch (Exception e) { Console.WriteLine(kind + " " + e); failures++; }
    finally { Directory.Delete(tmp, true); }
}
return failures;

static async Task<bool> VerifyTitle(System.Diagnostics.ProcessStartInfo launch, string kind)
{
    launch.Environment["KED_VERIFY_LAUNCH"] = "1";
    foreach (var k in new[] { "KED_CAPTURE_ROOT", "KED_STUDIO_READING", "KED_WORKSPACE_SESSION", "KED_WORKBENCH_TICKET" }) launch.Environment.Remove(k);
    var log = Path.GetFullPath($"artifacts/L09-{kind}-{Guid.NewGuid():N}.log");
    foreach (var arg in new[] { "-logFile", log, "-screen-fullscreen", "0", "-screen-width", "960", "-screen-height", "540" }) launch.ArgumentList.Add(arg);
    using var child = System.Diagnostics.Process.Start(launch)!;
    bool ready = false;
    try
    {
        for (int i = 0; i < 120 && !child.HasExited; i++)
        {
            await Task.Delay(250);
            try
            {
                using var stream = new FileStream(log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                using var reader = new StreamReader(stream);
                string trace = reader.ReadToEnd();
                if (trace.Contains("KED_START_REJECTED")) break;
                if (trace.Contains("KED_TITLE_READY")) { ready = true; break; }
            }
            catch (IOException) { } // Unity may still be opening the log.
        }
        Console.WriteLine($"Player {kind} ready={ready} exited={child.HasExited}");
        if (!ready) Console.Error.WriteLine($"Player startup failed. See {log}");
        return ready && !child.HasExited;
    }
    finally
    {
        if (!child.HasExited)
        {
            child.CloseMainWindow();
            if (!child.WaitForExit(5000)) child.Kill();
        }
        child.WaitForExit();
    }
}
