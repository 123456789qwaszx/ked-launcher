using System.Security.Cryptography;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace Kl.Core;

public enum CastingKind { Portrait, Background, Music }

public sealed record CastingField(CastingKind Kind, string Key, string Label, string Detail);
public sealed record CastingOption(CastingKind Kind, string Path, string Label, LibraryItem? Package = null)
{
    public override string ToString() => Package == null ? Label : $"{Label}  ·  창고 {Package.Id[..6]}";
}

public sealed record CastingPlan(string Project, string Story, string Revision, IReadOnlyList<CastingField> Fields,
    IReadOnlyList<CastingOption> Options, IReadOnlyDictionary<string, string> Saved, IReadOnlyList<string> Warnings,
    bool HasDialogue, bool CanCompose, bool HasDraft);

public sealed record CastingResult(string? Problem, int Copied = 0, int Scenes = 0);
internal sealed record CastingFile(string Format, Dictionary<string, string> Bindings, Dictionary<string, string> Outputs)
{
    internal const string Version = "ked-casting/1";
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    internal static CastingFile Read(byte[]? bytes)
    {
        if (bytes == null) return new(Version, new(), new());
        if (JsonSerializer.Deserialize<CastingFile>(bytes, Json) is not { Format: Version, Bindings: not null, Outputs: not null } saved
            || saved.Bindings.Values.Any(string.IsNullOrWhiteSpace))
            throw new InvalidDataException("읽을 수 없는 배정표입니다. casting.json을 확인하세요.");
        return saved;
    }

    internal byte[] Write() => JsonSerializer.SerializeToUtf8Bytes(this, Json);
    internal static string Hash(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));
}

internal sealed record CastingSource(string Project, string Story, byte[] Manuscript, byte[]? Previous, CastingFile Saved)
{
    internal string Revision => CastingFile.Hash(Manuscript) + "/" + (Previous == null ? "-" : CastingFile.Hash(Previous));
    internal string Folder => ContentUnit.Resolve(Project, $"stories/{Story}");
    internal string Settings => ContentUnit.Resolve(Folder, "casting.json");

    internal static CastingSource Read(string root, string name)
    {
        ContentUnit.RejectLink(root);
        ContentUnit.CheckPath(name);
        if (name.Contains('/') || KedProject.Read(root).Project?.Stories.SingleOrDefault(s => s.Name == name)?.Manuscript is not { } file)
            throw new InvalidDataException("선택한 이야기의 원고 한 개가 필요합니다.");
        string folder = ContentUnit.Resolve(root, $"stories/{name}");
        ContentUnit.RejectLink(file);
        string path = ContentUnit.Resolve(folder, "casting.json");
        byte[]? previous = File.Exists(path) ? File.ReadAllBytes(path) : null;
        return new(root, name, File.ReadAllBytes(file), previous, CastingFile.Read(previous));
    }

    // Story Director의 장면 파일 이름 규칙. 충돌한 이름으로 두 장면을 잘못 연결하지 않는다.
    private static string Token(string text) => new(text.Trim().Select(c => char.IsLetterOrDigit(c) ? c : '_').ToArray());

    internal List<CastingField> Fields()
    {
        using var manifest = JsonDocument.Parse(Manuscript);
        var root = manifest.RootElement;
        List<CastingField> fields = [];
        HashSet<string> files = new(StringComparer.OrdinalIgnoreCase);
        if (root.ValueKind != JsonValueKind.Object) throw new InvalidDataException("원고 목차 형식이 잘못되었습니다.");
        if (root.TryGetProperty("speakers", out var speakers))
        {
            foreach (var speaker in speakers.EnumerateArray())
            {
                string name = Text(speaker, "name");
                string key = speaker.TryGetProperty("characterId", out var id) ? id.GetString() ?? "" : "";
                fields.Add(new(CastingKind.Portrait, $"speaker/{name}", name, key));
            }
        }
        if (root.TryGetProperty("chapters", out var chapters))
        {
            foreach (var chapter in chapters.EnumerateArray())
            {
                string chapterId = Text(chapter, "chapterId");
                if (!chapter.TryGetProperty("episodes", out var episodes)) continue;
                foreach (string scene in episodes.EnumerateArray().Select(e => Text(e, "sceneId")).Distinct())
                {
                    string file = $"{Token(chapterId)}_{Token(scene)}.yarn";
                    if (!files.Add(file)) throw new InvalidDataException($"장면 파일 이름이 겹칩니다. {file}");
                    fields.Add(new(CastingKind.Background, "background/" + file, scene, chapterId));
                    fields.Add(new(CastingKind.Music, "music/" + file, scene, chapterId));
                }
            }
        }
        if (fields.Select(f => f.Key).Distinct().Count() != fields.Count)
            throw new InvalidDataException("이름이 같은 화자가 있습니다.");
        if (fields.Count == 0) throw new InvalidDataException("Story Director에서 화자 또는 장면을 만든 뒤 저장하세요.");
        return fields;

        static string Text(JsonElement item, string key) =>
            item.TryGetProperty(key, out var value) && value.GetString() is { Length: > 0 } text
                ? text : throw new InvalidDataException($"원고에 {key} 값이 없습니다.");
    }

    internal static CastingOption? Option(string path, LibraryItem? package)
    {
        string[] parts = path.Split('/');
        string stem = Path.GetFileNameWithoutExtension(path);
        if (!Valid(stem)) return null;
        return parts switch
        {
            ["assets", "portraits", var actor, var pose, _] when Valid(actor) && Valid(pose)
                && path.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
                => new(CastingKind.Portrait, path, $"{actor}  /  {pose}  /  {stem}", package),
            ["assets", "backgrounds", _] when path.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
                => new(CastingKind.Background, path, stem, package),
            ["assets", "audio", _] when path.EndsWith(".wav", StringComparison.OrdinalIgnoreCase)
                => new(CastingKind.Music, path, stem, package),
            _ => null,
        };
        static bool Valid(string key) => key.Length > 0 && key.All(c => char.IsLetterOrDigit(c) || c is '_' or '-' or '.');
    }
}
