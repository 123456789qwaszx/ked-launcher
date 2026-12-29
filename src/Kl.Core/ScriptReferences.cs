using Ked.Presentation.Core;
using St.Authoring.Reading;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Ked.AssetKeys;

namespace Kl.Core;

// 내장 라이브러리로 사용처를 조회한다.
internal static class ScriptReferences
{
    internal sealed record Use(string Catalog, string Name, string Location, AssetKey? Key);

    internal static string Fingerprint(string root, IEnumerable<string> files)
    {
        var rows = new StringBuilder();
        foreach (var path in files.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal))
        {
            using var input = File.OpenRead(ContentUnit.Resolve(root, path));
            rows.Append(path).Append('\t').Append(Convert.ToHexStringLower(SHA256.HashData(input))).Append('\n');
        }
        return CastingFile.Hash(Encoding.UTF8.GetBytes(rows.ToString()));
    }

    internal static List<Use> Read(string root, ProjectManifest manifest, string[] files, string before)
    {
        root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
        var read = ScriptAssets.Read(root, StageCommandSpecTable.Default);
        if (before != Fingerprint(root, files) ||
            manifest != KedProject.Parse(File.ReadAllBytes(ContentUnit.Resolve(root, KedProject.FileName))))
            throw new InvalidDataException("검사 중 프로젝트 또는 재생본이 바뀌었습니다. 다시 검사하세요.");
        return Validate(read, root, manifest.ProjectId, before, files);
    }

    internal static List<Use> Validate(AssetUses data, string root, string id, string fingerprint, string[] files)
    {
        var yarn = files.Where(f => f.EndsWith(".yarn", StringComparison.OrdinalIgnoreCase)).ToHashSet(StringComparer.Ordinal);
        if (data.Project != root || data.ProjectId != id || data.Fingerprint != fingerprint ||
            data.Scripts != yarn.Count || data.Problems.Count != 0)
            throw new InvalidDataException("작품과 재생본 지문 또는 판독 오류를 확인하세요.");

        var result = new List<Use>();
        foreach (var use in data.Uses)
        {
            if (!yarn.Contains(use.File) || use.Scene != Path.GetFileNameWithoutExtension(use.File) ||
                string.IsNullOrWhiteSpace(use.Command) || string.IsNullOrWhiteSpace(use.Name) || string.IsNullOrWhiteSpace(use.Catalog))
                throw new InvalidDataException($"대본 참조 오류 · {use.File}");
            string location = $"{use.File} · {use.Scene} · {use.Line} · {use.Command}";
            var catalog = use.Catalog;
            var key = use.Resolved;
            AssetKind? expected = catalog switch
            {
                "background" => AssetKind.Background, "cutin_panel" => AssetKind.CutInPanel,
                "popup" => AssetKind.Popup, "bgm" or "sfx" or "voice" => AssetKind.Audio,
                "face" => AssetKind.Portrait, _ => null
            };
            if (key?.Kind != expected || key is not null && ProjectAssets.Parse(key.Kind, key.Value).Value != key.Value) throw new InvalidDataException($"{location} · {catalog} 참조를 확정하지 못했습니다.");
            result.Add(new(catalog, use.Name, location, key));
        }
        return result;
    }

    private static string Required(JsonElement obj, string field) =>
        obj.GetProperty(field).GetString() is { Length: > 0 } value ? value : throw new InvalidDataException($"빈 값 · {field}");

    internal static AssetKey Canonical(JsonElement obj)
    {
        var name = Required(obj, "kind");
        if (!Enum.TryParse<AssetKind>(name, out var kind) || !Enum.IsDefined(kind) || kind.ToString() != name)
            throw new InvalidDataException($"알 수 없는 자료 종류 · {name}");
        string value = Required(obj, "key");
        var key = ProjectAssets.Parse(kind, value);
        if (key.Value != value) throw new InvalidDataException($"정규 키를 사용하세요 · {value} → {key.Value}");
        return key;
    }
}
