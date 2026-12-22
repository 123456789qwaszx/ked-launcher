using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;

namespace Kl.Core;

// 런처와 배포용 시작 프로그램이 함께 쓰는 실행 규약. 로컬 설치 기록이나 셸을 사용하지 않는다.
internal static class GameStart
{
    internal const string SkipRegistration = "KED_PLAYER_SKIP_REGISTRATION";
    public const string FileName = "start.json";
    public const string Format = "ked-start/1";
    public const string HomeFormat = "ked-start/2";

    private static string[] DistributionArguments(JsonElement root, string story)
    {
        static bool Id(string text) => Guid.TryParseExact(text, "N", out var id) && id != Guid.Empty && text == id.ToString("N");
        var b = root.GetProperty("binding");
        string Value(string key) => b.GetProperty(key).GetString() ?? "";
        string projectId = Value("projectId"), targetId = Value("targetId"), templateId = Value("templateId");
        string version = Value("version"), fingerprint = Value("fingerprint");
        if (root.EnumerateObject().Count() != 6 || b.EnumerateObject().Count() != 9 ||
            Value("format") != "ked-player-selection/2" || story != Value("story") ||
            !Id(projectId) || !Id(targetId) || projectId == targetId ||
            templateId is not ("ked-template-classic" or "ked-template-cycle") ||
            version.Split('.') is not { Length: 3 } parts || parts.Any(part => !int.TryParse(part, out var n) ||
                n < 0 || n.ToString(System.Globalization.CultureInfo.InvariantCulture) != part) ||
            fingerprint.Length != 64 || !fingerprint.All(char.IsAsciiHexDigitLower) ||
            b.GetProperty("contentVersion").GetInt32() != 1 || b.GetProperty("saveVersion").GetInt32() != 1)
            throw new InvalidDataException("배포 대상과 게임의 저장 정보를 확인하세요.");
        return LaunchArguments("distributionHome", projectId, targetId, templateId, version, story);
    }

    internal static string[] LaunchArguments(string intent, string projectId, string targetId, string templateId,
        string version, string story) =>
        ["--ked-launch", intent, "--project-id", projectId, "--target-id", targetId, "--template-id", templateId,
            "--template-version", version, "--target-story", story, "--content-version", "1", "--save-version", "1"];

    public static ProcessStartInfo Prepare(string root)
    {
        static string Child(string parent, string name)
        {
            if (string.IsNullOrWhiteSpace(name) || name.Length > 255 || name.StartsWith('.') || name.EndsWith('.') ||
                name.Trim() != name || name.Any(char.IsControl) || name.IndexOfAny(['/', '\\', ':', '*', '?', '"', '<', '>', '|']) >= 0)
                throw new InvalidDataException("배포 파일 이름을 확인하세요.");
            string path = Path.Combine(parent, name);
            if (File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))
                throw new InvalidDataException("배포 폴더 안에 링크가 있습니다.");
            return path;
        }

        root = Path.GetFullPath(root);
        using var input = File.OpenRead(Child(root, FileName));
        if (input.Length > 8192) throw new InvalidDataException("시작 정보가 너무 큽니다.");
        using var document = JsonDocument.Parse(input, new JsonDocumentOptions { AllowDuplicateProperties = false });
        string Get(string key) => document.RootElement.GetProperty(key).GetString() ?? "";
        string id = Get("edition"), run = Get("player"), story = Get("story");
        bool home = Get("format") == HomeFormat;
        if (!home && (Get("format") != Format || document.RootElement.TryGetProperty("binding", out _)) || !Guid.TryParseExact(id, "N", out _) || !run.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("작품의 시작 정보가 잘못되었습니다.");
        string player = Child(root, "Player");
        string exe = Child(player, run);
        using var binary = File.OpenRead(exe);
        if (Convert.ToHexStringLower(SHA256.HashData(binary)) != Get("sha256"))
            throw new InvalidDataException("Player가 변경되었습니다. 배포본 전체를 다시 풀어 주세요.");
        string project = Child(Child(root, "Content"), id);
        _ = Child(project, "ked-project.json");
        string chapters = Child(Child(Child(project, "game"), "story"), story);
        if (!Directory.EnumerateFiles(chapters, "*.progression.json", SearchOption.AllDirectories).Any() ||
            !Directory.EnumerateFiles(chapters, "*.yarn", SearchOption.AllDirectories).Any())
            throw new InvalidDataException("재생할 이야기 파일이 없습니다.");
        var start = new ProcessStartInfo(exe)
        {
            WorkingDirectory = player,
            UseShellExecute = false,
            Environment = { [SkipRegistration] = "1" },
            ArgumentList = { "--project", project }
        };
        start.Environment.Remove("KED_STUDIO_READING");
        start.Environment.Remove("KED_WORKSPACE_SESSION");
        string[] args = home ? DistributionArguments(document.RootElement, story) : ["--story", story];
        if (home && args.Contains("ked-template-cycle"))
            _ = Child(Child(Child(project, "game"), "cycle"), "schedule.json");
        foreach (string arg in args) start.ArgumentList.Add(arg);
        return start;
    }
}
