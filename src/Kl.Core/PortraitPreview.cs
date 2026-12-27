using System.Text.Json;
using Ked.AssetKeys;

namespace Kl.Core;

// 경로와 이름만 먼저 읽는다. 표정 선택은 복사할 ContentUnit을 변경하지 않는다.
public sealed class PortraitPreview
{
    private readonly Dictionary<(string Outfit, string Code), string> _pictures = [];
    private readonly Dictionary<string, string> _names = new(StringComparer.Ordinal);
    private readonly Func<string, byte[]?> _read;
    public string Key { get; }
    public bool HasSettings { get; }
    public string? Warning { get; }
    public IReadOnlyList<string> Outfits { get; }
    public IReadOnlyList<string> Codes { get; }
    public int Count(string outfit) => _pictures.Keys.Count(k => k.Outfit == outfit);
    public bool Has(string outfit, string code) => _pictures.ContainsKey((outfit, code));
    public string Label(string code) => _names.TryGetValue(code, out var name) ? $"{code} · {name}" : code;

    public byte[]? Picture(string outfit, string code) =>
        _pictures.TryGetValue((outfit, code), out var path) ? _read(path) : null;

    internal PortraitPreview(ContentUnit unit, string[] paths, Func<string, byte[]> settings, Func<string, byte[]?> read)
    {
        unit.CheckFiles(paths);
        Key = ProjectAssets.Actor(unit.Name);
        _read = read;
        string config = unit.Target + "/character.json";
        foreach (string path in paths)
        {
            if (path == config) continue;
            var key = ProjectAssets.Key(path).Value.Split('/');
            _pictures.Add((key[1], key[2]), path);
        }
        Outfits = _pictures.Keys.Select(k => k.Outfit).Distinct().Order(StringComparer.Ordinal).ToArray();
        Codes = _pictures.Keys.Select(k => k.Code).Distinct().Order(StringComparer.Ordinal).ToArray();
        HasSettings = paths.Contains(config);
        if (!HasSettings) return;
        try
        {
            using var input = new MemoryStream(settings(config));
            using var json = JsonDocument.Parse(input);
            var root = json.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("format", out var format) ||
                format.ValueKind != JsonValueKind.String || format.GetString() != "ked-character/1")
                throw new InvalidDataException("인물 설정 형식을 확인하세요.");
            if (root.TryGetProperty("expressions", out var names) && names.ValueKind == JsonValueKind.Object)
                foreach (var pair in names.EnumerateObject())
                    if (AssetKey.NormalizeFace(pair.Name) is { } code && pair.Value.ValueKind == JsonValueKind.String &&
                        pair.Value.GetString()?.Trim() is { Length: > 0 } name)
                        _names[code] = name;
        }
        catch (Exception e) when (e is JsonException or IOException or InvalidDataException or UnauthorizedAccessException)
        {
            Warning = "설정에서 표정 이름을 읽지 못했습니다. " + e.Message;
        }
    }
}

public sealed partial class LauncherSession
{
    private const int PortraitSettingsLimit = 1024 * 1024;

    public PortraitPreview DescribePortrait(ContentUnit unit, string? project, LibraryItem? item, string? package)
    {
        unit.Validate();
        if (!unit.IsPortrait) throw new InvalidDataException("인물을 선택하세요.");
        if (project != null)
        {
            EnsureProject(project);
            string[] paths = unit.SourceFiles(project).ToArray();
            byte[] Read(string relative, int limit)
            {
                ContentUnit.RejectLink(project);
                using var file = File.OpenRead(ContentUnit.Resolve(project, relative));
                if (file.Length > limit) throw new InvalidDataException("미리보기 크기를 초과했습니다.");
                var bytes = new byte[file.Length];
                file.ReadExactly(bytes);
                return bytes;
            }
            return new(unit, paths, path => Read(path, PortraitSettingsLimit),
                path => ContentPackage.PreviewPng(Read(path, 8388608)));
        }
        if (item?.Unit != unit) throw new InvalidDataException("인물 패키지를 다시 선택하세요.");
        string file = package ?? ContentUnit.Resolve(_paths.LibraryDirectory, item.FileName);
        FileStream Open()
        {
            ContentUnit.RejectLink(Path.GetDirectoryName(Path.GetFullPath(file))!);
            ContentUnit.RejectLink(file);
            return File.OpenRead(file);
        }
        using var input = Open();
        Dictionary<string, string> hashes = [];
        ContentPackage.Read(input, false, expected: item, paths: hashes);
        return new(unit, hashes.Keys.ToArray(),
            path => ContentPackage.ReadPreviewPart(input, path, hashes[path], PortraitSettingsLimit),
            path =>
            {
                using var stream = Open();
                return ContentPackage.Preview(stream, item, path);
            });
    }
}
