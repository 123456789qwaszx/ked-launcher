using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;

namespace Kl.Core;

// 런처와 배포용 시작 프로그램이 함께 쓰는 실행 규약. 로컬 설치 기록이나 셸을 사용하지 않는다.
internal static class GameStart
{
    internal const string SkipRegistration = "KED_PLAYER_SKIP_REGISTRATION";
    public const string FileName = "start.json";
    public const string Format = "ked-start/3";

    internal static void CheckName(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 255 || name.StartsWith('.') || name.EndsWith('.') ||
            name.Trim() != name || name.Any(char.IsControl) || name.IndexOfAny(['/', '\\', ':', '*', '?', '"', '<', '>', '|']) >= 0)
            throw new InvalidDataException("배포 파일 이름을 확인하세요.");
    }

    public static ProcessStartInfo Prepare(string root)
    {
        static string Child(string parent, string name)
        {
            CheckName(name);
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
        string id = Get("edition"), run = Get("player");
        if (Get("format") != Format || document.RootElement.EnumerateObject().Count() != 4 ||
            !Guid.TryParseExact(id, "N", out var edition) || edition == Guid.Empty || id != edition.ToString("N") ||
            !run.EndsWith(".exe", StringComparison.Ordinal) || run.Length == 4 ||
            run[..^4].Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('_' or '-')))
            throw new InvalidDataException("작품의 시작 정보가 잘못되었습니다.");
        string player = Child(root, "Player");
        string exe = Child(player, run);
        using var binary = File.OpenRead(exe);
        if (Convert.ToHexStringLower(SHA256.HashData(binary)) != Get("sha256"))
            throw new InvalidDataException("Player가 변경되었습니다. 배포본 전체를 다시 풀어 주세요.");
        string project = Child(Child(root, "Content"), id);
        using var metadata = File.OpenRead(Child(project, "ked-project.json"));
        if (metadata.Length > 65536) throw new InvalidDataException("작품 명세가 너무 큽니다.");
        using var manifest = JsonDocument.Parse(metadata, new JsonDocumentOptions { AllowDuplicateProperties = false });
        var info = manifest.RootElement;
        if (info.GetProperty("format").GetString() != "ked-project/2" ||
            !info.TryGetProperty("distribution", out var flag) || flag.ValueKind != JsonValueKind.True ||
            !Guid.TryParseExact(info.GetProperty("projectId").GetString(), "N", out var projectId) || projectId == Guid.Empty ||
            info.GetProperty("projectId").GetString() != projectId.ToString("N"))
            throw new InvalidDataException("배포용 작품 명세를 확인하세요.");
        string game = Child(project, "game");
        string chapters = Child(game, "script");
        _ = Child(chapters, "index.json");
        if (!Directory.EnumerateFiles(chapters, "*.progression.json").Any() ||
            !Directory.EnumerateFiles(chapters, "*.yarn").Any())
            throw new InvalidDataException("재생할 이야기 파일이 없습니다.");
        if (info.GetProperty("template").GetProperty("id").GetString() == TemplateBinding.Cycle)
            _ = Child(Child(game, "cycle"), "schedule.json");
        var start = new ProcessStartInfo(exe)
        {
            WorkingDirectory = player,
            UseShellExecute = false,
            Environment = { [SkipRegistration] = "1" },
            ArgumentList = { "--project", project, "--ked-launch", "distributionHome" }
        };
        start.Environment.Remove("KED_STUDIO_READING");
        start.Environment.Remove("KED_WORKSPACE_SESSION");
        start.Environment.Remove("KED_WORKBENCH_TICKET");
        return start;
    }
}
