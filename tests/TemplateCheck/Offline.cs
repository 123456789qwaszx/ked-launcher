using System.IO.Compression;
using System.Security.Cryptography;
using Kl.Core;

// 묶음을 만드는 PC에서만 실행한다. 설치기와 폴더 공급을 그대로 써서 빈 작업 폴더에 조립한다.
internal static class Offline
{
    private static readonly (string Tool, string Tag, string Sha)[] Editors =
    [
        ("ked-story-director", "v0.14.0", "e1250aa6d2d36b14ad36ef1690cbaafd4dc1cc375f34d2d7dbcffd8d9beedd2d"),
        ("ked-story-assets", "v0.7.0", "089e5ee54066d025caec2fef10d8ef659e4e6757fd9d331e5ec0f1c5517832fe"),
        ("ked-story-tools", "v0.4.0", "83f6c9631622cda5f4d4826581fc1972599ec47dfcf9e1f5fe5c7387cc20fe90")
    ];

    internal static async Task<int> Build(string[] args)
    {
        if (args.Length is not (4 or 8))
        {
            Console.Error.WriteLine("--offline <게시 폴더> <공급 폴더> <새 ZIP> [<Classic ZIP/폴더> <지문> <Cycle ZIP/폴더> <지문>]");
            return 2;
        }
        string output = Path.GetFullPath(args[3]);
        string tmp = Directory.CreateTempSubdirectory("ked-offline-").FullName;
        string staged = output + "." + Guid.NewGuid().ToString("N") + ".partial";
        try
        {
            if (File.Exists(output)) throw new IOException("기존 묶음을 덮어쓰지 않습니다.");
            var paths = new LauncherPaths(Path.Combine(tmp, "KED"));
            foreach (var name in new[] { "KedLauncher.exe", "tools.json", "export/KedStart.exe" })
            {
                string target = Path.Combine(paths.Root, name);
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(Path.Combine(args[1], name), target);
            }
            string feed = Path.Combine(tmp, "feed");
            foreach (var (tool, tag, digest) in Editors)
            {
                string dir = Directory.CreateDirectory(Path.Combine(feed, tool, tag)).FullName;
                var raw = File.ReadAllBytes(Path.Combine(args[2], tool, "release.json"));
                if (Convert.ToHexStringLower(SHA256.HashData(raw)) != digest) throw new InvalidDataException(tool + " 릴리스 지문 불일치");
                File.WriteAllBytes(Path.Combine(dir, "release.json"), raw);
                foreach (var package in Directory.GetFiles(Path.Combine(args[2], tool), "*.zip"))
                    File.Copy(package, Path.Combine(dir, Path.GetFileName(package)));
            }
            var session = new LauncherSession(paths, ToolsFile.Read(paths.ToolsFile), new FolderReleaseSource(feed),
                new SystemProcessStarter(), new(0,9,0));
            await session.RefreshAsync(default);
            foreach (var (tool, tag, _) in Editors)
            {
                var result = await session.InstallAsync(tool, null, default);
                if (!result.Ok) throw new InvalidDataException(tool + " · " + result.Reason);
                Console.WriteLine(tool + " " + tag);
            }
            if (!File.Exists(Path.Combine(paths.ToolDirectory("ked-story-tools"), "0.4.0", "st.exe")))
                throw new InvalidDataException("st.exe 누락");
            for (int i = 4; i < args.Length; i += 2)
            {
                var (game, problem) = session.InstallTemplate(args[i], args[i+1].Trim());
                if (game == null) throw new InvalidDataException(problem);
                if (game.Manifest.TemplateId != (i == 4 ? "ked-template-classic" : "ked-template-cycle"))
                    throw new InvalidDataException("템플릿 순서 또는 제품을 확인하세요.");
                Console.WriteLine(game.Label + " · " + game.Fingerprint);
            }
            var license = File.ReadAllBytes(Path.Combine(args[2], "Pretendard-LICENSE.txt"));
            if (Convert.ToHexStringLower(SHA256.HashData(license)) != "85fce85e25260b03777bf10373d3bd9363b9da96d9e0ca86a280dd37ed7667a0")
                throw new InvalidDataException("에셋 도구 글꼴 고지문 확인 필요");
            Directory.CreateDirectory(Path.Combine(paths.Root, "licenses"));
            File.WriteAllBytes(Path.Combine(paths.Root, "licenses/Pretendard-Assets.txt"), license);
            Directory.CreateDirectory(Path.Combine(paths.Root, "studio"));
            File.WriteAllText(Path.Combine(paths.Root, "studio/offline"), args.Length == 8 ? "games" : "tools");
            File.WriteAllText(Path.Combine(paths.Root, "시작 안내.txt"),
                "쓰기 가능한 빈 폴더에 모두 풀어 KedLauncher.exe를 실행하세요. 게임 구성 → 게임 템플릿에서 견본을 체험하거나 작품 사본을 만듭니다.\r\n" +
                (args.Length == 8 ? "Classic과 Cycle을 설치했습니다." : "편집 도구 3종이 설치되어 있습니다. 게임은 폴더 또는 ZIP으로 직접 가져오세요."));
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
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
        { Console.Error.WriteLine(e.Message); return 1; }
        finally { File.Delete(staged); Directory.Delete(tmp, true); }
    }
}
