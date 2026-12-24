namespace Kl.Core;

// 탐색 정보는 패키지의 실행 경로나 설치 권한을 결정하지 않는다.
public sealed record CatalogScreenshot(string Title, string Path);

public sealed record TemplateInfo(string Name, string Purpose, string[] Tags, string SuitableFor,
    string Flow, string Considerations, string Editing)
{
    public CatalogScreenshot[] Screenshots { get; init; } = [];

    internal void Check()
    {
        static bool Text(string? s, int max) => s is { Length: > 0 } && s.Length <= max &&
            s.Trim() == s && !s.Any(char.IsControl);
        if (Screenshots is not { Length: <= 12 } ||
            Screenshots.Any(p => p == null || !Text(p.Title, 32) || !Text(p.Path, 120) ||
                p.Path.Split('/') is not ["screenshots", _] ||
                Path.GetExtension(p.Path).ToLowerInvariant() is not (".png" or ".jpg" or ".webp")) ||
            Screenshots.DistinctBy(p => p.Path, StringComparer.OrdinalIgnoreCase).Count() != Screenshots.Length)
            throw new InvalidDataException("스크린샷의 제목과 파일 경로를 확인하세요.");
        if (!Text(Name, 48) || !Text(Purpose, 96) || Tags is not { Length: >= 1 and <= 5 } ||
            Tags.Any(t => !Text(t, 16)) || Tags.Distinct(StringComparer.OrdinalIgnoreCase).Count() != Tags.Length ||
            !Text(SuitableFor, 320) || !Text(Flow, 320) || !Text(Considerations, 320) || !Text(Editing, 160))
            throw new InvalidDataException("템플릿의 용도, 태그와 상세 설명을 확인하세요.");
    }
}

public sealed record CatalogTemplate(string Id, TemplateInfo Info, IReadOnlyList<InstalledTemplate> Versions,
    bool NeedsRepair)
{
    public const string Classic = "ked-template-classic";
    public const string Cycle = TemplateBinding.Cycle;

    private static readonly Dictionary<string, TemplateInfo> BuiltIn = new()
    {
        [Classic] = new("Classic", "선택에 따라 대화와 결말이 달라지는 이야기", ["대화", "선택지", "분기"],
            "대사와 장면의 순서가 중요한 작품에 어울립니다. 생방송 중 전화를 받을지에 따라 다른 장면을 보여줄 수 있습니다.",
            "대사를 따라가다 선택지에서 다른 장면으로 이동합니다. 갈라진 이야기를 다시 합칠 수 있습니다.",
            "날짜별 일정을 정하고 다음 회차로 넘기는 작품에는 Cycle을 살펴보세요.",
            "대화창 그림, 본문 크기, 아래 여백"),
        [Cycle] = new("Cycle", "하루씩 일정을 진행하고 여러 회차를 반복하는 이야기", ["날짜", "일정", "회차"],
            "정해진 기간 동안 무엇을 했는지가 중요한 작품에 어울립니다. 사흘 동안의 방송 일정을 직접 정할 수 있습니다.",
            "날짜별로 장면을 배치하고 일정이 끝나면 새 회차를 시작합니다.",
            "달력 없이 장면과 선택지만 연결하는 작품에는 Classic이 간단합니다.",
            "대화창, 날짜 표시, 새 회차 규칙")
    };

    public static string Family(string id) => BuiltIn.TryGetValue(id, out var info) ? info.Name : id;
    public static TemplateInfo Describe(InstalledTemplate package) =>
        package.Manifest.Catalog ?? BuiltIn[package.Manifest.TemplateId];

    public static IReadOnlyList<CatalogTemplate> From(IReadOnlyList<TemplateEntry> entries)
    {
        var groups = entries.ToLookup(e => e.Id, StringComparer.Ordinal);
        var result = new List<CatalogTemplate>();
        foreach (var id in BuiltIn.Keys.Concat(groups.Select(g => g.Key)).Distinct(StringComparer.Ordinal))
        {
            var versions = groups[id].Select(e => e.Package).OfType<InstalledTemplate>()
                .OrderByDescending(p => ToolVersion.TryParse(p.Manifest.Version, out var v) ? v : default).ToArray();
            var info = versions.Length == 0 ? BuiltIn.GetValueOrDefault(id) : Describe(versions[0]);
            if (info != null) result.Add(new(id, info, versions, groups[id].Any(e => e.Problem != null)));
        }
        return result;
    }
}
