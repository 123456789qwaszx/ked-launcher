using System.Buffers.Binary;
using System.Text.Json;

namespace Kl.Core;

/// <summary>기본 소재는 런처에 동봉된 목록만 읽는다. 개인 보관함과 작품 폴더를 검색하지 않는다.</summary>
public sealed class BasicMaterial
{
    public static IReadOnlyList<string> Categories { get; } = ["배경", "BGM", "효과음", "감정표현", "화면 효과"];
    public string Category { get; }
    public string Name { get; }
    public string Tags { get; }
    public string? Set { get; }
    public ContentImport File { get; }
    public TimeSpan? Duration { get; }
    public string Size { get; } = "";

    private sealed record Entry(string Category, string File, string Name, string Tags, string? Set = null);

    private BasicMaterial(string root, Entry entry)
    {
        if (string.IsNullOrWhiteSpace(entry.Name) || string.IsNullOrWhiteSpace(entry.File))
            throw new InvalidDataException("소재 이름과 파일을 확인하세요.");
        Category = entry.Category;
        Name = entry.Name;
        Tags = entry.Tags ?? "";
        Set = string.IsNullOrWhiteSpace(entry.Set) ? null : entry.Set;
        var path = ContentUnit.Resolve(root, entry.File);
        string kind = (Category, entry.File.Split('/')) switch
        {
            ("배경", ["backgrounds", _]) => "배경",
            ("BGM" or "효과음", ["audio", _]) => "소리",
            ("감정표현", ["emojis", _]) => "이모지",
            ("화면 효과", ["cutin-panels", _]) => "컷인",
            ("화면 효과", ["popups", _]) => "팝업",
            _ => throw new InvalidDataException("소재 종류와 경로를 확인하세요.")
        };
        var source = new ContentImport(path, kind, Path.GetFileNameWithoutExtension(path));
        if (source.Problem() is { } problem) throw new InvalidDataException(problem);
        var review = LauncherSession.ReviewMedia(source);
        File = review.File ?? throw new InvalidDataException(review.Problem);
        using var input = System.IO.File.OpenRead(path);
        if (kind == "소리") Duration = WaveDuration(input);
        else
        {
            Span<byte> header = stackalloc byte[24];
            input.ReadExactly(header);
            int w = BinaryPrimitives.ReadInt32BigEndian(header[16..]);
            int h = BinaryPrimitives.ReadInt32BigEndian(header[20..]);
            if (w <= 0 || h <= 0 || w > 4096 || h > 4096 || (long)w * h > 10000000)
                throw new InvalidDataException("그림 크기를 확인하세요.");
            Size = $"{w} × {h}";
        }
    }

    // 부가 정보가 붙은 WAV도 실제 데이터 구간만 센다.
    internal static TimeSpan WaveDuration(Stream input)
    {
        using var reader = new BinaryReader(input, System.Text.Encoding.UTF8, leaveOpen: true);
        if (reader.ReadUInt32() != 0x46464952) throw new InvalidDataException("WAV 형식이 아닙니다.");
        long end = 8L + reader.ReadUInt32();
        if (reader.ReadUInt32() != 0x45564157 || end > input.Length)
            throw new InvalidDataException("WAV 헤더를 확인하세요.");
        uint rate = 0, length = 0;
        int chunks = 0;
        while (input.Position + 8 <= end && (rate == 0 || length == 0))
        {
            if (++chunks > 4096) throw new InvalidDataException("WAV 구간 수를 확인하세요.");
            uint id = reader.ReadUInt32(), size = reader.ReadUInt32();
            long next = input.Position + size;
            if (next > end) throw new InvalidDataException("WAV 데이터가 잘렸습니다.");
            if (id == 0x20746d66 && size >= 16) // fmt
            {
                input.Position += 8;
                rate = reader.ReadUInt32();
            }
            if (id == 0x61746164) length = size; // data
            input.Position = next + (size & 1);
        }
        if (rate == 0 || length == 0) throw new InvalidDataException("WAV 길이를 읽을 수 없습니다.");
        var duration = TimeSpan.FromSeconds((double)length / rate);
        if (duration > TimeSpan.FromMilliseconds(int.MaxValue)) throw new InvalidDataException("WAV 길이를 확인하세요.");
        return duration;
    }

    public static LibraryList<BasicMaterial> ReadCatalog() => ReadCatalog(Path.Combine(AppContext.BaseDirectory, "BasicMaterials"));

    internal static LibraryList<BasicMaterial> ReadCatalog(string root)
    {
        var items = new List<BasicMaterial>();
        var errors = new List<string>();
        var targets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        static bool Failed(Exception e) => e is IOException or UnauthorizedAccessException or InvalidDataException
            or JsonException or ArgumentException or NotSupportedException;
        try
        {
            ContentUnit.RejectLink(root);
            using var source = System.IO.File.OpenRead(ContentUnit.Resolve(root, "catalog.json"));
            using var json = JsonDocument.Parse(source);
            if (json.RootElement.ValueKind != JsonValueKind.Array) throw new InvalidDataException("소재 목록 형식을 확인하세요.");
            foreach (var row in json.RootElement.EnumerateArray())
            {
                try
                {
                    var entry = row.Deserialize<Entry>(JsonSerializerOptions.Web) ?? throw new InvalidDataException("빈 항목입니다.");
                    var item = new BasicMaterial(root, entry);
                    if (!targets.Add(item.File.Unit().Target)) throw new InvalidDataException($"중복 소재 · {item.Name}");
                    items.Add(item);
                }
                catch (Exception e) when (Failed(e)) { errors.Add(e.Message); }
            }
        }
        catch (Exception e) when (Failed(e)) { errors.Add(e.Message); }
        return new(items, errors);
    }
}

public sealed partial class LauncherSession
{
    // 목록에서 강조한 프로젝트와 작업 공간에서 열린 프로젝트는 다를 수 있다.
    // 사용자가 확인한 폴더·명세를 고정하고 현재 작업 공간이나 최근 목록은 바꾸지 않는다.
    public (int Added, int Skipped, string? Problem) AddBasicMaterials(ProjectView target, IReadOnlyList<BasicMaterial> items)
    {
        string root = target.Folder;
        void CheckTarget()
        {
            ContentUnit.RejectLink(root);
            RequireStableProject(root);
            if (ReadEditableProject(root).Project?.Manifest != target.Manifest)
                throw new InvalidDataException("대상 프로젝트가 바뀌었습니다. 다시 선택하세요.");
        }

        try
        {
            CheckTarget();
            var stamp = LedgerStamp(root);
            var incoming = new List<Incoming>();
            using var batch = new CastingBatch(root);
            var index = ProjectAssets.Index(ProjectAssets.Scan(root));
            foreach (var item in items)
            {
                var file = item.File;
                var unit = file.Unit();
                string destination = Destination(root, unit, out bool exists, index);
                if (exists) continue;
                string stage = Path.Combine(batch.Root, $"material-{incoming.Count}");
                incoming.Add(PackCopy(batch, stage, unit, file.Pack, null, file));
                batch.Add(stage, destination);
            }
            if (incoming.Count == 0) return (0, items.Count, null);
            TrackImports(root, batch, incoming.Select(p => p.Credit).ToArray());
            index = ProjectAssets.Index(ProjectAssets.Scan(root));
            foreach (var part in incoming)
            {
                part.Check();
                Destination(root, part.Package.Item.Unit, out bool exists, index);
                if (exists) throw new InvalidDataException("추가 중에 같은 이름의 소재가 생겼습니다. 다시 확인하세요.");
            }
            if (LedgerStamp(root) != stamp) throw new InvalidDataException("프로젝트의 출처 기록이 바뀌었습니다.");
            CheckTarget();
            batch.Commit();
            return (incoming.Count, items.Count - incoming.Count, null);
        }
        catch (Exception e) when (ContentError(e)) { return (0, 0, e.Message); }
    }
}
