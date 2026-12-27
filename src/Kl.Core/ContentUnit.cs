using System.Text.Json;

namespace Kl.Core;

/// <summary>한 번에 복사할 파일 또는 폴더. 이름과 종류는 프로젝트 안의 자리에서만 얻는다.</summary>
public sealed record ContentUnit(string Target)
{
    public bool IsStory => Target == KedProject.StoryFolderName;
    internal bool IsPortrait => Target.StartsWith("assets/portraits/", StringComparison.Ordinal);
    internal bool IsFolder => IsStory || IsPortrait;

    public string Name => IsFolder ? Path.GetFileName(Target)
        : Target.StartsWith("motions/", StringComparison.Ordinal) ? Path.GetFileName(Target)[..^KedProject.MotionAuthoringSuffix.Length]
        : Path.GetFileNameWithoutExtension(Target);

    public string Kind => Target.Split('/') switch
    {
        ["story"] => "원고",
        ["motions", _] => "모션",
        ["assets", "portraits", _] => "인물",
        ["assets", "backgrounds", _, ..] => "배경",
        ["assets", "cutin-panels", _, ..] => "컷인",
        ["assets", "popups", _, ..] => "팝업",
        ["assets", "emojis", _, ..] => "이모지",
        ["assets", "audio", _, ..] => "소리",
        _ => throw new InvalidDataException("지원하지 않는 에셋입니다."),
    };

    private static bool HasSuffix(string name, string suffix)
        => name.Length > suffix.Length && name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase);

    private static bool Supported(string target) => target.Split('/') switch
    {
        ["story"] or ["assets", "portraits", _] => true,
        ["motions", var file] => HasSuffix(file, KedProject.MotionAuthoringSuffix),
        ["assets", "portraits", ..] => false,
        _ => ProjectAssets.Kind(target) != null,
    };

    internal void Validate()
    {
        CheckPath(Target);
        if (IsPortrait) ProjectAssets.Key(Target + "/a/01.png");
        else if (ProjectAssets.Kind(Target) != null) ProjectAssets.Key(Target);
        if (!Supported(Target))
            throw new InvalidDataException("지원하지 않는 종류 또는 확장자입니다.");
    }

    // Windows에서 같은 자리를 가리키는 이름, 장치명, 드라이브와 대체 데이터 스트림도 거른다.
    internal static void CheckPath(string path)
    {
        if (string.IsNullOrEmpty(path) || path.Length > 768)
            throw new InvalidDataException("패키지 경로의 길이가 잘못되었습니다.");
        foreach (string part in path.Split('/'))
        {
            if (part.Length is 0 or > 255 || part.StartsWith('.') || part.EndsWith('.') || part.Trim() != part ||
                part.Any(char.IsControl) || part.IndexOfAny(['\\', ':', '*', '?', '"', '<', '>', '|']) >= 0 ||
                part.Split('.')[0].TrimEnd().ToUpperInvariant() is "CON" or "PRN" or "AUX" or "NUL" or "CONIN$" or "CONOUT$" or
                    ['C', 'O', 'M', >= '0' and <= '9' or '¹' or '²' or '³'] or ['L', 'P', 'T', >= '0' and <= '9' or '¹' or '²' or '³'])
                throw new InvalidDataException("사용할 수 없는 패키지 경로입니다.");
        }
    }

    internal void CheckFiles(IEnumerable<string> files)
    {
        HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);
        int manuscripts = 0, faces = 0;
        foreach (string file in files)
        {
            CheckPath(file);
            if (!seen.Add(file))
                throw new InvalidDataException("같은 파일이 두 번 들어 있습니다.");
            if (!IsFolder && file == Target)
                continue;
            if (!file.StartsWith(Target + "/", StringComparison.Ordinal))
                throw new InvalidDataException("패키지 대상과 파일의 위치가 다릅니다.");
            switch (file[(Target.Length + 1)..].Split('/'))
            {
                case [KedProject.ManuscriptFile] when IsStory:
                    manuscripts++;
                    break;
                case ["chapters", var name] when IsStory && HasSuffix(name, ".vnstory.json"):
                case ["character.json"] when IsPortrait:
                    break;
                case [_, var name] when IsPortrait && HasSuffix(name, ".png"):
                    faces++;
                    break;
                default:
                    throw new InvalidDataException("이 패키지에 넣을 수 없는 파일입니다.");
            }
        }
        if (IsPortrait) ProjectAssets.Index(seen);
        if (seen.Count == 0 || IsStory && manuscripts != 1 || IsPortrait && faces == 0)
            throw new InvalidDataException("원고 목차 한 개 또는 인물의 표정 그림이 필요합니다.");
    }

    internal static string[] StoryFiles(Stream input)
    {
        using JsonDocument document = JsonDocument.Parse(input);
        if (document.RootElement.ValueKind != JsonValueKind.Object ||
            !document.RootElement.TryGetProperty("files", out var files) || files.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException("원고에서 판 목록을 찾지 못했습니다.");
        return files.EnumerateArray().Select(file =>
        {
            if (file.ValueKind != JsonValueKind.Object || !file.TryGetProperty("path", out var path) ||
                path.ValueKind != JsonValueKind.String)
                throw new InvalidDataException("원고의 판 경로가 잘못되었습니다.");
            string relative = path.GetString()!.Replace('\\', '/');
            CheckPath(relative);
            if (relative.Split('/') is not ["chapters", var name] || !HasSuffix(name, ".vnstory.json"))
                throw new InvalidDataException("chapters 폴더 바로 아래의 판만 지원합니다.");
            return relative;
        }).ToArray();
    }

    // 각 단계에서 링크를 거부한다. 아직 존재하지 않는 설치 폴더는 허용한다.
    internal static string Resolve(string root, string relative)
    {
        CheckPath(relative);
        string current = root;
        foreach (string part in relative.Split('/'))
        {
            current = Path.Combine(current, part);
            RejectLink(current);
        }
        return current;
    }

    internal static void RejectLink(string path)
    {
        if (new FileInfo(path).LinkTarget is not null || Path.Exists(path) && File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))
            throw new InvalidDataException($"링크 경로는 지원하지 않습니다. {Path.GetFileName(path)}");
    }

    internal static IEnumerable<ContentUnit> Discover(ProjectView project)
    {
        if (project.Story?.Manuscript != null) yield return new(KedProject.StoryFolderName);
        var files = ProjectAssets.Scan(project.Folder);
        ProjectAssets.Index(files);
        var portraits = new HashSet<string>(StringComparer.Ordinal);
        foreach (var file in files)
        {
            if (file.Split('/') is ["assets", "portraits", var actor, ..])
            {
                if (ProjectAssets.Kind(file) != null && portraits.Add(actor))
                    yield return new($"assets/portraits/{actor}");
            }
            else yield return new(file);
        }
        var motions = Resolve(project.Folder, "motions");
        if (!Directory.Exists(motions)) yield break;
        foreach (var entry in Directory.EnumerateFiles(motions).Order(StringComparer.Ordinal))
        {
            RejectLink(entry);
            var target = "motions/" + Path.GetFileName(entry);
            if (!Path.GetFileName(entry).StartsWith('.') && Supported(target)) yield return new(target);
        }
    }

    internal IEnumerable<string> SourceFiles(string root)
    {
        Validate();
        string folder = Resolve(root, Target);
        if (!IsFolder)
        {
            yield return Target;
            yield break;
        }
        if (IsStory)
        {
            string manuscript = Resolve(folder, KedProject.ManuscriptFile);
            if (!File.Exists(manuscript)) throw new InvalidDataException("원고 목차가 없습니다.");
            yield return Target + "/" + KedProject.ManuscriptFile;
            using var input = File.OpenRead(manuscript);
            foreach (string path in StoryFiles(input))
                yield return Target + "/" + path;
            yield break;
        }
        foreach (var file in DistributionStory.Walk(root, Target))
            if (file == Target + "/character.json" || HasSuffix(file, ".png")) yield return file;
    }
}
