using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

namespace Kl.Core.Tests;

/// <summary>시험마다 쓰고 버리는 폴더.</summary>
internal sealed class TempFolder : IDisposable
{
    public TempFolder()
    {
        Root = Path.Combine(Path.GetTempPath(), "kl-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Root);
    }

    public string Root { get; }

    public string Sub(string name)
    {
        string path = Path.Combine(Root, name);
        Directory.CreateDirectory(path);
        return path;
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(Root, recursive: true);
        }
        catch (IOException)
        {
            // 임시 폴더다 — 남아도 시험의 결과와 상관없다.
        }
    }
}

/// <summary>
/// 지어낸 릴리스를 폴더에 짓는다 — <see cref="FolderReleaseSource"/>가 읽는 꼴(docs/SPEC.md §4.3).
/// 툴의 이름 · 판 · 짝은 모두 지어낸 것이다.
/// </summary>
internal static class Fake
{
    public const string Tool = "ked-fake-tool";

    public const string Run = "Fake.exe";

    public static string Manifest(
        string tool,
        string version,
        string name = "Fake Tool",
        string? commit = "aaaaaaa1",
        string part = "presentation-core",
        string? sha256 = null,
        string platform = ToolInstaller.Platform,
        string format = "ked-release/1",
        string run = Run)
    {
        string pins = commit is null ? string.Empty : $$""", "pins": [ { "repo": "ked-presentation-runtime", "part": "{{part}}", "commit": "{{commit}}" } ]""";
        string hash = sha256 is null ? string.Empty : $$""", "sha256": "{{sha256}}" """;

        return $$"""
            {
              "format": "{{format}}",
              "tool": "{{tool}}",
              "name": "{{name}}",
              "summary": "지어낸 툴",
              "version": "{{version}}",
              "packages": { "{{platform}}": { "asset": "{{tool}}-v{{version}}.zip", "run": "{{run}}"{{hash}} } }{{pins}},
              "formats": { "reads": ["fake/1"], "writes": ["fake-out/1"] }
            }
            """;
    }

    /// <summary>릴리스 하나를 짓는다 — <c>release.json</c>과 zip. zip에는 여는 파일과 <paramref name="extraEntries"/>가 든다.</summary>
    public static string Release(
        string sourceRoot,
        string tool,
        string version,
        string? manifestJson = null,
        bool withHash = false,
        bool withRunFile = true,
        string? commit = "aaaaaaa1",
        string part = "presentation-core",
        string name = "Fake Tool",
        params string[] extraEntries)
    {
        string directory = Path.Combine(sourceRoot, tool, "v" + version);
        Directory.CreateDirectory(directory);

        string zipPath = Path.Combine(directory, $"{tool}-v{version}.zip");

        using (ZipArchive archive = ZipFile.Open(zipPath, ZipArchiveMode.Create))
        {
            if (withRunFile)
            {
                Write(archive, Run, $"fake {version}");
            }

            if (tool == "ked-fake-player")
            {
                Write(archive, "UnityPlayer.dll", "unity");
                Write(archive, "Fake_Data/globalgamemanagers", "game");
                Write(archive, "GameAssembly.dll", "assembly");
            }
            Write(archive, "data/readme.txt", "곁의 파일");

            foreach (string entry in extraEntries)
            {
                Write(archive, entry, "x");
            }
        }

        string? hash = withHash ? Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(zipPath))) : null;
        File.WriteAllText(
            Path.Combine(directory, LauncherPaths.ManifestFileName),
            manifestJson ?? Manifest(tool, version, name, commit, part, hash));

        return directory;
    }

    public static ToolsFile Tools(params string[] tools) => new("fake-owner", tools.Length == 0 ? [Tool] : tools);

    private static void Write(ZipArchive archive, string name, string text)
    {
        using Stream stream = archive.CreateEntry(name).Open();
        stream.Write(Encoding.UTF8.GetBytes(text));
    }
}

/// <summary>
/// 지어낸 프로젝트 폴더를 짓는다(런타임 docs/PLAN_player.md §4의 꼴) — 이름 · 이야기 · 파일의 내용은 모두 지어낸 것이다.
/// </summary>
internal static class FakeProject
{
    /// <summary>프로젝트의 뿌리를 세운다 — <c>ked-project.json</c>만. 폴더의 경로를 돌려준다.</summary>
    public static string Make(string parent, string folderName = "작품", string? name = "지어낸 작품", string? player = null)
    {
        string project = Path.Combine(parent, folderName);
        Directory.CreateDirectory(project);

        string nameLine = name is null ? string.Empty : $$""", "name": "{{name}}" """;
        string playerLine = player is null ? string.Empty : $$""", "player": "{{player}}" """;
        File.WriteAllText(Path.Combine(project, KedProject.FileName), $$"""{ "format": "ked-project/1"{{nameLine}}{{playerLine}} }""");
        return project;
    }

    /// <summary>이야기 하나를 더한다 — 원고 · 연출 층 · 게임 쪽의 진행 JSON을 고른 대로. 이야기 폴더를 돌려준다.</summary>
    public static string AddStory(string project, string story, bool manuscript = true, bool staging = false, bool game = false)
    {
        string folder = Path.Combine(project, KedProject.StoriesFolderName, story);
        Directory.CreateDirectory(folder);

        if (manuscript)
        {
            File.WriteAllText(Path.Combine(folder, story + KedProject.ManuscriptSuffix), "{}");
        }

        if (staging)
        {
            Directory.CreateDirectory(Path.Combine(folder, KedProject.StagingFolderName));
        }

        if (game)
        {
            string gameFolder = Path.Combine(project, KedProject.GameFolderName, KedProject.GameStoryFolderName, story);
            Directory.CreateDirectory(gameFolder);
            File.WriteAllText(Path.Combine(gameFolder, story + "_01.progression.json"), "{}");
        }

        return folder;
    }

    /// <summary>몸짓 저작본 하나를 더한다 — 파일의 경로를 돌려준다.</summary>
    public static string AddMotions(string project, string name = "cards")
    {
        string folder = Path.Combine(project, KedProject.MotionsFolderName);
        Directory.CreateDirectory(folder);

        string file = Path.Combine(folder, name + KedProject.MotionAuthoringSuffix);
        File.WriteAllText(file, "{}");
        return file;
    }
}

internal sealed class FakeStarter : IProcessStarter
{
    public EditorPresence Presence { get; set; }
    public EditorPresence InspectEditor(string executable, out int[] ids)
    {
        ids = Presence == EditorPresence.ProcessOnly ? [123, 456] : [];
        return Presence;
    }

    public string? StudioTicket { get; private set; }
    public StartResult StartStudioPlayer(string fileName, string workingDirectory, IReadOnlyList<string> arguments, string? ticket)
    {
        StudioTicket = ticket;
        return Start(fileName, workingDirectory, arguments);
    }

    public List<(string File, string Directory)> Started { get; } = [];

    /// <summary>켤 때 넘긴 인자 — <see cref="Started"/>와 같은 차례.</summary>
    public List<IReadOnlyList<string>> Arguments { get; } = [];
    public string? EditorSession { get; private set; }
    public StartResult StartEditor(string file, string directory, IReadOnlyList<string> arguments, string session)
    {
        EditorSession = session;
        return Start(file, directory, arguments);
    }

    public List<string> Opened { get; } = [];

    /// <summary>켠 프로세스가 곧바로 끝난 것으로 보이게 한다 — 꺼 두면 아직 도는 것이다(켜지는 중).</summary>
    public bool ExitsAtOnce { get; set; }
    public Func<bool>? CloseRequested { get; set; }

    /// <summary>켜지 못한 까닭 — 있으면 켜지 않는다.</summary>
    public string? Problem { get; set; }

    public StartResult Start(string fileName, string workingDirectory, IReadOnlyList<string> arguments)
    {
        if (Problem is { } problem)
        {
            return new StartResult(null, problem);
        }

        Started.Add((fileName, workingDirectory));
        Arguments.Add(arguments);
        return new StartResult(new FakeProcess(this), null);
    }

    public string? Open(string url)
    {
        Opened.Add(url);
        return null;
    }

    private sealed class FakeProcess(FakeStarter starter) : IStartedProcess
    {
        public int Id => 1234;
        public bool HasExited => starter.ExitsAtOnce;
        public bool RequestClose() => starter.CloseRequested?.Invoke() ?? false;
    }
}

internal static class StarterFixture
{
    public static string Prepare(LauncherPaths paths, string player, int minor = 6)
    {
        string assets = Path.Combine(paths.VersionDirectory(player, new(0, minor, 0)), LauncherSession.SampleFolderName, "assets");
        foreach (string image in new[] { "backgrounds/dune_dusk.png", "portraits/maru/a/02.png", "portraits/maru/a/03.png" })
        {
            string file = Path.Combine(assets, image);
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllBytes(file, Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII="));
        }
        File.WriteAllText(Path.Combine(assets, "portraits/maru/character.json"), "{}");
        Directory.CreateDirectory(Path.Combine(assets, "audio"));
        File.WriteAllBytes(Path.Combine(assets, "audio/bazaar_theme.wav"), [.. "RIFF0000WAVE"u8, .. new byte[32]]);
        return assets;
    }
}

internal static class TemplateFixture
{
    internal static string First(LauncherPaths paths, InstalledTemplate game, bool autoPlay = true)
    {
        string folder = Directory.CreateDirectory(Path.Combine(paths.Root, "studio")).FullName;
        string path = Path.Combine(folder, "first-template.json");
        File.WriteAllText(path, System.Text.Json.JsonSerializer.Serialize(new
        {
            format = "ked-first-template/1", templateId = game.Manifest.TemplateId,
            version = game.Manifest.Version, fingerprint = game.Fingerprint, autoPlay
        }));
        return path;
    }

    internal static string Dialogue => Path.Combine(AppContext.BaseDirectory, "templates", "dialogue");

    internal static void EnableEditor(string root, DialogueSpec? spec = null)
    {
        var path = Path.Combine(root, "ked-template.json");
        var json = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllBytes(path))!;
        json["editVersion"] = 1;
        Directory.CreateDirectory(Path.Combine(root, "Editor"));
        foreach (var file in Directory.EnumerateFiles(Path.Combine(Dialogue, "Editor")))
        {
            string entry = "Editor/" + Path.GetFileName(file);
            var destination = Path.Combine(root, entry);
            if (entry == "Editor/dialogue.json" && spec != null)
                File.WriteAllBytes(destination, System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(spec, System.Text.Json.JsonSerializerOptions.Web));
            else File.Copy(file, destination);
            json["files"]!.AsArray().Add(new System.Text.Json.Nodes.JsonObject
            {
                ["path"] = entry,
                ["sha256"] = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(destination)))
            });
        }
        File.WriteAllText(path, json.ToJsonString());
    }

    internal static string Package(TempFolder temp, string game)
    {
        string source = Path.Combine(AppContext.BaseDirectory, "templates", game);
        string root = temp.Sub(game);
        void Write(string relative, string value)
        {
            string file = Path.Combine(root, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, value);
        }
        File.Copy(Path.Combine(source, "ked-template.json"), Path.Combine(root, "ked-template.json"));
        Write("Player/KedPlayer.exe", "test-player");
        Write("Player/UnityPlayer.dll", "unity");
        Write("Player/GameAssembly.dll", "il2cpp");
        Write("Player/KedPlayer_Data/globalgamemanagers", game);
        Write("Notices.txt", "Test only\n");
        string content = Path.Combine(source, "content");
        foreach (var file in Directory.GetFiles(content, "*", SearchOption.AllDirectories))
        foreach (var prefix in new[] { "sample-project", "Starter" })
            Write(prefix + "/" + Path.GetRelativePath(content, file), File.ReadAllText(file));
        return root;
    }
}
