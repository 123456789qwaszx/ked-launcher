using System.IO.Compression;
using System.Security.Cryptography;
using Kl.Core;

// 묶음을 만드는 PC에서만 실행한다. 설치기와 폴더 공급을 그대로 써서 빈 작업 폴더에 조립한다.
internal static class Offline
{
    internal static async Task<int> Build(string[] args)
    {
        if (args.Length is not (5 or 9))
        {
            Console.Error.WriteLine("--offline <게시 폴더> <공급 폴더> <새 ZIP> <Director release.json SHA-256> [<Classic ZIP/폴더> <지문> <Cycle ZIP/폴더> <지문>]");
            return 2;
        }
        string output = Path.GetFullPath(args[3]);
        string tmp = Directory.CreateTempSubdirectory("ked-offline-").FullName;
        string staged = output + "." + Guid.NewGuid().ToString("N") + ".partial";
        try
        {
            if (File.Exists(output)) throw new IOException("기존 묶음을 덮어쓰지 않습니다.");
            var paths = new LauncherPaths(Path.Combine(tmp, "KED"));
            foreach (var name in new[] { "KedLauncher.exe", "tools.json", "export/KedStart.exe",
                "workbench/KedWorkbench.exe", "workbench/workbench.json" })
            {
                string target = Path.Combine(paths.Root, name);
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(Path.Combine(args[1], name), target);
            }
            Kl.App.WorkbenchPackage.Check(Path.Combine(paths.Root, "workbench/KedWorkbench.exe"));
            string materials = Path.Combine(args[1], "BasicMaterials");
            foreach (var file in Directory.EnumerateFiles(materials, "*", SearchOption.AllDirectories))
            {
                var target = Path.Combine(paths.Root, "BasicMaterials", Path.GetRelativePath(materials, file));
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(file, target);
            }
            const string tool = "ked-story-director";
            string feed = Path.Combine(tmp, "feed");
            var raw = File.ReadAllBytes(Path.Combine(args[2], tool, "release.json"));
            if (!Convert.ToHexString(SHA256.HashData(raw)).Equals(args[4], StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Director 릴리스 지문 불일치");
            using var manifest = System.Text.Json.JsonDocument.Parse(raw);
            if (!manifest.RootElement.TryGetProperty("version", out var version) ||
                !ToolVersion.TryParse(version.GetString(), out var director) || director < new ToolVersion(0,14,2))
                throw new InvalidDataException("내장 합성을 지원하는 Director 0.14.2 이상이 필요합니다.");
            var dir = Directory.CreateDirectory(Path.Combine(feed, tool, "v" + director)).FullName;
            File.WriteAllBytes(Path.Combine(dir, "release.json"), raw);
            foreach (var package in Directory.GetFiles(Path.Combine(args[2], tool), "*.zip"))
                File.Copy(package, Path.Combine(dir, Path.GetFileName(package)));
            var session = new LauncherSession(paths, ToolsFile.Read(paths.ToolsFile), new FolderReleaseSource(feed),
                new SystemProcessStarter(), LauncherSession.DevelopmentVersion);
            await session.RefreshAsync(default);
            var result = await session.InstallAsync(tool, null, default);
            if (!result.Ok) throw new InvalidDataException(tool + " · " + result.Reason);
            Console.WriteLine(tool + " " + director);
            for (int i = 5; i < args.Length; i += 2)
            {
                var (game, problem) = session.InstallTemplate(args[i], args[i+1].Trim());
                if (game == null) throw new InvalidDataException(problem);
                if (game.Manifest.TemplateId != (i == 5 ? "ked-template-classic" : "ked-template-cycle"))
                    throw new InvalidDataException("템플릿 순서 또는 제품을 확인하세요.");
                Console.WriteLine(game.Label + " · " + game.Fingerprint);
            }
            var license = File.ReadAllBytes(Path.Combine(args[2], "Pretendard-LICENSE.txt"));
            if (Convert.ToHexStringLower(SHA256.HashData(license)) is not
                ("85fce85e25260b03777bf10373d3bd9363b9da96d9e0ca86a280dd37ed7667a0" or
                 "54819ca01490e0334be917dbe5109596cc61be0a93ebd3fb528ced35b6537d94"))
                throw new InvalidDataException("에셋 도구 글꼴 고지문 확인 필요");
            Directory.CreateDirectory(Path.Combine(paths.Root, "licenses"));
            File.WriteAllBytes(Path.Combine(paths.Root, "licenses/Pretendard-Assets.txt"), license);
            Directory.CreateDirectory(Path.Combine(paths.Root, "studio"));
            File.WriteAllText(Path.Combine(paths.Root, "studio/offline"), args.Length == 9 ? "games" : "tools");
            File.WriteAllText(Path.Combine(paths.Root, "시작 안내.txt"),
                "쓰기 가능한 빈 폴더에 모두 풀어 KedLauncher.exe를 실행하세요. 게임 구성 → 게임 템플릿에서 견본을 체험하거나 작품 사본을 만듭니다.\r\n" +
                (args.Length == 9 ? "Classic과 Cycle을 설치했습니다." : "Workbench와 Story Director가 설치되어 있습니다. 게임은 폴더 또는 ZIP으로 직접 가져오세요."));
            using (var zip = ZipFile.Open(staged, ZipArchiveMode.Create))
            foreach (string file in Directory.EnumerateFiles(paths.Root, "*", SearchOption.AllDirectories))
            {
                var name = Path.GetRelativePath(paths.Root, file).Replace('\\','/');
                if (name.Split('/')[0] is "cache" or "downloads" or "state.json" || name == "templates/.install.lock") continue;
                zip.CreateEntryFromFile(file, name, CompressionLevel.Fastest);
            }
            File.Move(staged, output);
            return 0;
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or System.Text.Json.JsonException)
        { Console.Error.WriteLine(e.Message); return 1; }
        finally { File.Delete(staged); Directory.Delete(tmp, true); }
    }
}
