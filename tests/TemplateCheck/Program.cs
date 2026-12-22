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
        new SystemProcessStarter(), new(0, 9, 0));
    var (game, problem) = session.InstallTemplate(args[0], args[1]);
    if (game == null) throw new InvalidDataException(problem);
    Console.WriteLine($"{game.Label} · {game.Manifest.TemplateId} · {game.Fingerprint}");
    foreach (bool sample in new[] { true, false })
    {
        string name = sample ? "견본" : "시작 작품";
        var copy = session.CreateTemplateProject(game, temp, name, sample);
        if (copy.Project == null) throw new InvalidDataException(copy.Problem);
        var result = session.CheckDistribution(copy.Project.Folder, game.Manifest.Story, false);
        if (result.Review is not { } review) throw new InvalidDataException(result.Problem);
        var zip = session.ExportDistribution(review, temp, name);
        if (zip.Problem != null) throw new InvalidDataException(zip.Problem);
        Console.WriteLine($"{name} · {review.Episodes} 에피소드 · {review.Lines}줄 · 재생 자료 {review.Content.Length}개 · 게임 파일 {review.Runtime.Length}개");
        foreach (string warning in review.Warnings) Console.WriteLine("검토 · " + warning);
    }
    return 0;
}
catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException or ArgumentException)
{
    Console.Error.WriteLine(e.Message);
    return 1;
}
finally { Directory.Delete(temp, true); }
