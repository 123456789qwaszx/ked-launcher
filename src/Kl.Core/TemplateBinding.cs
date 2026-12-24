using System.Text.Json;

namespace Kl.Core;

// 작품과 배포본은 같은 판독기와 인수 목록을 쓴다.
public sealed record TemplateBinding(string Format, string ProjectId, string TargetId, string TemplateId, string Version,
    string Fingerprint, int ContentVersion, int SaveVersion, string Story)
{
    public const string Protocol = "ked-player-selection/2";

    internal const string Cycle = "ked-template-cycle";
    internal static bool ValidId(string id) => id is { Length: > 13 and <= 64 } &&
        id.StartsWith("ked-template-", StringComparison.Ordinal) && id[^1] != '-' &&
        !id.Contains("--", StringComparison.Ordinal) &&
        id.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '-');
    internal static bool Digest(string hash) => hash.Length == 64 && hash.All(char.IsAsciiHexDigitLower);

    internal static TemplateBinding Read(byte[] bytes)
    {
        using var document = JsonDocument.Parse(bytes, new JsonDocumentOptions { AllowDuplicateProperties = false, MaxDepth = 3 });
        return Read(document.RootElement);
    }

    internal static TemplateBinding Read(JsonElement value)
    {
        static bool Id(string id) => Guid.TryParseExact(id, "N", out var g) && g != Guid.Empty && id == g.ToString("N");
        string Text(string key) => value.TryGetProperty(key, out var item) && item.ValueKind == JsonValueKind.String
            ? item.GetString()! : throw new JsonException($"선택 항목을 확인하세요 · {key}");
        int Number(string key) => value.TryGetProperty(key, out var item) && item.ValueKind == JsonValueKind.Number &&
            item.TryGetInt32(out var number) ? number : throw new JsonException($"세대를 확인하세요 · {key}");
        if (value.ValueKind != JsonValueKind.Object || value.EnumerateObject().Count() != 9)
            throw new JsonException("작품의 선택 파일에 허용된 항목만 사용하세요.");
        var b = new TemplateBinding(Text("format"), Text("projectId"), Text("targetId"), Text("templateId"),
            Text("version"), Text("fingerprint"), Number("contentVersion"), Number("saveVersion"), Text("story"));
        if (b is not { Format: Protocol, ContentVersion: 1, SaveVersion: 1 } || !Id(b.ProjectId) || !Id(b.TargetId) ||
            b.ProjectId == b.TargetId || !ValidId(b.TemplateId) || !ToolVersion.TryParse(b.Version, out _) ||
            !Digest(b.Fingerprint))
            throw new InvalidDataException("작품의 템플릿 선택이 손상되었습니다. 백업한 ked-player.json을 복구하세요.");
        GameStart.CheckName(b.Story);
        return b;
    }

    internal string[] LaunchArguments(string intent) =>
        ["--ked-launch", intent, "--project-id", ProjectId, "--target-id", TargetId, "--template-id", TemplateId,
            "--template-version", Version, "--target-story", Story, "--content-version", "1", "--save-version", "1"];

    internal TemplateBinding NewCopy() => this with { ProjectId = Guid.NewGuid().ToString("N"), TargetId = Guid.NewGuid().ToString("N") };
}
