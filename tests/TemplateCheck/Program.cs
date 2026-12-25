using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using Kl.Core;

// 생산자가 건넨 사본을 실제 설치기와 배포 검사로 확인한다. 게임이나 편집기를 실행하지 않는다.
if (args.FirstOrDefault() == "--offline") return await Offline.Build(args);
if (args.Length != 3)
{
    Console.Error.WriteLine("사용법 · dotnet run --project tests/TemplateCheck -c Release -- <폴더 또는 ZIP> <manifest SHA-256> <KedStart.exe>");
    return 2;
}

string temp = Directory.CreateTempSubdirectory("ked-check-").FullName;
try
{
    var paths = new LauncherPaths(Path.Combine(temp, "launcher"));
    var export = Directory.CreateDirectory(Path.Combine(paths.Root, "export"));
    File.Copy(args[2], Path.Combine(export.FullName, "KedStart.exe"));
    var session = new LauncherSession(paths, new ToolsFile("test", []), new FolderReleaseSource(temp),
        new SystemProcessStarter(), LauncherSession.DevelopmentVersion);
    var (game, problem) = session.InstallTemplate(args[0], args[1]);
    if (game == null) throw new InvalidDataException(problem);
    Console.WriteLine($"Launcher {session.LauncherVersion} · {game.Label} · {game.Manifest.TemplateId} · {game.Fingerprint}");
    bool summer = game.Manifest is { TemplateId: "ked-template-classic", Version: "0.7.2" };
    if (summer && game.Manifest is not { Name: "여름 주파수", Story: "summer_frequency", MinimumLauncher: "0.9.1" })
        throw new InvalidDataException("Classic 0.7.2의 견본 이름, 이야기와 최소 런처 버전을 확인하세요.");
    foreach (bool sample in new[] { true, false })
    {
        string name = sample ? "견본" : "시작 작품";
        var copy = session.CreateTemplateProject(game, temp, name, sample);
        if (copy.Project == null) throw new InvalidDataException(copy.Problem);
        if (summer)
        {
            var opened = session.OpenProject(copy.Project.Folder);
            if (opened.Project == null) throw new InvalidDataException(opened.Problem);
            var dialogue = session.OpenDialogue(opened.Project, session.SelectedPlayer(opened.Project));
            if (dialogue.Document?.Draft.Design is not { Background: not null, Portrait: null })
                throw new InvalidDataException(dialogue.Problem ?? "여름 주파수 대화창 미리보기 자료를 확인하세요.");
        }
        foreach (bool all in new[] { false, true })
        {
            string label = name + (all ? " 추가" : " 기본");
            var result = session.CheckDistribution(copy.Project.Folder, KedProject.StoryFolderName, all);
            if (result.Review is not { } review) throw new InvalidDataException(result.Problem);
            var zip = session.ExportDistribution(review, temp, label);
            if (zip.File == null) throw new InvalidDataException(zip.Problem);
            int checkedFiles = VerifyContent(zip.File, game.Manifest, sample, summer);
            Console.WriteLine($"{label} · {review.Episodes} 에피소드 · {review.Lines}줄 · 재생 자료 {review.Content.Length}개 · 원본 SHA-256 일치 {checkedFiles}개 · 게임 파일 {review.Runtime.Length}개");
            foreach (string warning in review.Warnings) Console.WriteLine("검토 · " + warning);
        }
    }
    return 0;
}
catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException or ArgumentException)
{
    Console.Error.WriteLine(e.Message);
    return 1;
}
finally { Directory.Delete(temp, true); }

static int VerifyContent(string file, TemplateManifest manifest, bool sample, bool summer)
{
    // 이 판의 기대 목록은 수집기와 독립적으로 유지한다. 해시는 설치 시 검증한 원본 명세에서 읽는다.
    string source = sample ? "sample-project/" : "Starter/";
    var hashes = manifest.Files.Where(f => f.Path.StartsWith(source, StringComparison.Ordinal))
        .ToDictionary(f => f.Path[source.Length..], f => f.Sha256);
    string[] required = summer ? [
        "game/archive.json", "game/ending.json", "game/emojis.json", "game/motions.json",
        "game/story/summer_frequency/summer_frequency_01.progression.json",
        "game/story/summer_frequency/summer_frequency_01_booth.yarn",
        "assets/title/logo.png", "assets/backgrounds/cover.png", "assets/backgrounds/booth.png",
        "assets/backgrounds/booth_listen.png", "assets/backgrounds/evening.png",
        "assets/audio/shore.wav", "assets/audio/tune.wav", "assets/audio/mic.wav", "assets/audio/reply.wav"
    ] : hashes.Keys.Where(path =>
        (manifest.TemplateId == "ked-template-cycle" && path == "game/cycle/schedule.json") ||
        (path.StartsWith($"game/story/{manifest.Story}/", StringComparison.Ordinal) &&
            (path.EndsWith(".yarn", StringComparison.OrdinalIgnoreCase) ||
             path.EndsWith(".progression.json", StringComparison.OrdinalIgnoreCase)))).ToArray();

    using var zip = ZipFile.OpenRead(file);
    using var start = zip.GetEntry("start.json")!.Open();
    using var doc = JsonDocument.Parse(start);
    string prefix = $"Content/{doc.RootElement.GetProperty("edition").GetString()}/";
    var verified = new HashSet<string>(StringComparer.Ordinal);
    foreach (var entry in zip.Entries.Where(e => e.FullName.StartsWith(prefix, StringComparison.Ordinal)))
    {
        string path = entry.FullName[prefix.Length..];
        if (path == "ked-project.json") continue; // 배포 이름으로 새로 쓴다.
        if (!verified.Add(path) || !(path.StartsWith("assets/", StringComparison.Ordinal) ||
            path.StartsWith("game/", StringComparison.Ordinal))) throw new InvalidDataException($"잘못된 배포 경로 · {path}");
        if (!hashes.TryGetValue(path, out var hash)) throw new InvalidDataException($"원본 누락 · {source}{path}");
        using var input = entry.Open();
        if (Convert.ToHexStringLower(SHA256.HashData(input)) != hash)
            throw new InvalidDataException($"배포 내용 변경 · {path}");
    }
    foreach (string path in required)
        if (!verified.Contains(path)) throw new InvalidDataException($"배포 누락 · {path}");
    return verified.Count;
}
