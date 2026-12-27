using Ked.AssetKeys;

namespace Kl.Core;

/// <summary>원본 파일과 작품에 들어갈 이름을 분리한다. 원본의 이름이나 위치는 바꾸지 않는다.</summary>
public sealed record ContentImport(string FilePath, string Kind, string Name)
{
    public static IReadOnlyList<string> Kinds(string path)
    {
        if (path.EndsWith(KedProject.ManuscriptSuffix, StringComparison.OrdinalIgnoreCase)) return ["원고"];
        return Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".png" => ["배경", "인물", "컷인", "팝업", "이모지"],
            ".wav" => ["소리"],
            _ => [],
        };
    }

    public static string SuggestName(string path)
    {
        var file = Path.GetFileName(path);
        var stem = file.EndsWith(KedProject.ManuscriptSuffix, StringComparison.OrdinalIgnoreCase)
            ? file[..^KedProject.ManuscriptSuffix.Length] : Path.GetFileNameWithoutExtension(file);
        if (Kinds(path).Contains("원고") && TitleProblem(stem) == null) return stem.Trim();
        var name = new string(stem.Select(c => Valid(c) ? c : '_').Take(80).ToArray()).Trim('.', '_');
        if (name.Length == 0) return "asset";
        try { ContentUnit.CheckPath(name); return name; }
        catch (InvalidDataException) { return "_" + name; }
    }

    private static bool Valid(char c) => char.IsLetterOrDigit(c) || c is '_' or '-' or '.';

    internal static string? TitleProblem(string title) =>
        string.IsNullOrWhiteSpace(title) || title.Length > 80 || title.Any(char.IsControl)
            ? "원고 표시 이름은 줄바꿈 없이 1~80자로 입력하세요." : null;

    public string? Problem()
    {
        if (!Kinds(FilePath).Contains(Kind)) return "PNG 그림, WAV 소리 또는 Story Director 원고(.vnproject.json)를 선택하세요.";
        if (Kind == "원고") return TitleProblem(Name);
        if (Name.Length is 0 or > 80) return "저장 이름은 1~80자로 입력하세요.";
        try { Unit().Validate(); }
        catch (InvalidDataException) { return "파일에 사용할 수 없는 이름입니다. 저장 이름을 바꾸세요."; }
        return null;
    }

    internal string? ReviewedHash { get; init; }
    internal string? ReviewedOrigin { get; init; }
    public ContentUnit Unit() => new(Kind switch
    {
        "원고" => KedProject.StoryFolderName,
        "인물" => ProjectAssets.Parse(AssetKind.Portrait, Name + "/a/01").NewProjectPath()[..^"/a/01.png".Length],
        "배경" => ProjectAssets.Parse(AssetKind.Background, Name).NewProjectPath(),
        "컷인" => ProjectAssets.Parse(AssetKind.CutInPanel, Name).NewProjectPath(),
        "팝업" => ProjectAssets.Parse(AssetKind.Popup, Name).NewProjectPath(),
        "이모지" => ProjectAssets.Parse(AssetKind.EmojiImage, Name).NewProjectPath(),
        "소리" => ProjectAssets.Parse(AssetKind.Audio, Name).NewProjectPath(),
        _ => throw new InvalidDataException("지원하지 않는 종류입니다."),
    });

    internal void CheckReview(ContentPackage.Verified actual, string? origin)
    {
        if (ReviewedHash != null && (actual.Manifest.Files.Single().Sha256 != ReviewedHash || origin != ReviewedOrigin))
            throw new InvalidDataException("확인 후 원본이나 출처가 바뀌었습니다. 다시 확인하세요.");
    }

    internal void Pack(Stream output)
    {
        if (Problem() is { } problem) throw new InvalidDataException(problem);
        string file = Path.GetFullPath(FilePath);
        string root = Path.GetDirectoryName(file)!;
        ContentUnit.RejectLink(root);
        ContentUnit.RejectLink(file);
        var unit = Unit();
        string main = unit.IsStory ? $"{unit.Target}/{KedProject.ManuscriptFile}"
            : unit.IsPortrait ? $"{unit.Target}/a/01.png" : unit.Target;
        List<string> paths = [main];
        using var input = File.OpenRead(file);
        if (unit.IsStory)
        {
            if (input.Length > 16 * 1024 * 1024) throw new InvalidDataException("원고 목차는 16 MiB까지 지원합니다.");
            foreach (string page in ContentUnit.StoryFiles(input))
                paths.Add($"{unit.Target}/{page}");
        }
        else
        {
            CastingMedia.CheckHeader(input, Kind == "소리", Path.GetFileName(file));
            if (input.Length < 33) throw new InvalidDataException("그림 파일이 잘렸습니다.");
        }
        input.Position = 0;
        // 선택한 목차와 그 안에 명시된 chapters/ 본문만 포함한다. 형제 파일이나 연출은 읽지 않는다.
        ContentPackage.PackFiles(unit, paths, path => path == main ? input
            : File.OpenRead(ContentUnit.Resolve(root, path[(unit.Target.Length + 1)..])), output);
    }
}

public sealed partial class LauncherSession
{
    public string LibraryFolder => _paths.LibraryDirectory;

    // 이름과 종류는 확인 화면에서 바꿀 수 있다. 원본 바이트와 출처는 확인 당시 값에 고정한다.
    public static (ContentImport? File, string? Problem) ReviewMedia(ContentImport file)
    {
        try
        {
            if (file.Kind == "원고" || !ContentImport.Kinds(file.FilePath).Contains(file.Kind))
                throw new InvalidDataException("PNG 또는 WAV를 선택하세요.");
            var origin = LooseEvidence(file);
            using var stream = File.OpenRead(file.FilePath);
            CastingMedia.CheckHeader(stream, file.Kind == "소리", Path.GetFileName(file.FilePath));
            if (stream.Length is < 33 or > 1024L * 1024 * 1024) throw new InvalidDataException("파일 크기를 확인하세요.");
            // 파일 전체를 메모리에 올리지 않고 끝이 잘린 입력을 걸러낸다.
            Span<byte> tail = stackalloc byte[12];
            if (file.Kind == "소리")
            {
                stream.Position = 4;
                stream.ReadExactly(tail[..4]);
                if (System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(tail) + 8L > stream.Length)
                    throw new InvalidDataException("WAV 파일이 잘렸습니다.");
            }
            else
            {
                stream.Position = stream.Length - tail.Length;
                stream.ReadExactly(tail);
                if (!tail.SequenceEqual(new byte[] { 0,0,0,0,73,69,78,68,174,66,96,130 }))
                    throw new InvalidDataException("PNG 파일 끝이 손상되었습니다.");
            }
            stream.Position = 0;
            string hash = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(stream));
            return (file with { ReviewedHash = hash, ReviewedOrigin = origin.Stamp }, null);
        }
        catch (Exception e) when (ContentError(e)) { return (null, e.Message); }
    }

    public LibraryResult ImportContent(ContentImport content, Listing? listing = null, bool confirmed = false)
        => SaveStoryTitle(Register(content.Pack, listing: listing, loose: content, confirmed: confirmed), content.Name);
}
