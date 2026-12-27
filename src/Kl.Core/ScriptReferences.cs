using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Ked.AssetKeys;

namespace Kl.Core;

// Program.Main의 전역 st.txt 등록을 피하고 동봉된 CLI의 공개 진입점을 호출한다.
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
        using var output = new StringWriter();
        using var error = new StringWriter();
        int status = St.Cli.StCli.Run(["assets", root, "--json"], output, error);
        if (status != 0) throw new InvalidDataException($"st assets · {error.ToString().Trim()}");
        if (before != Fingerprint(root, files) ||
            manifest != KedProject.Parse(File.ReadAllBytes(ContentUnit.Resolve(root, KedProject.FileName))))
            throw new InvalidDataException("검사 중 프로젝트 또는 재생본이 바뀌었습니다. 다시 검사하세요.");
        return Validate(output.ToString(), root, manifest.ProjectId, before, files);
    }

    internal static List<Use> Validate(string json, string root, string id, string fingerprint, string[] files)
    {
        using var doc = JsonDocument.Parse(json, new JsonDocumentOptions { AllowDuplicateProperties = false });
        var data = doc.RootElement;
        var yarn = files.Where(f => f.EndsWith(".yarn", StringComparison.OrdinalIgnoreCase)).ToHashSet(StringComparer.Ordinal);
        if (data.GetProperty("format").GetString() != "st-assets/3" || !data.GetProperty("ok").GetBoolean() ||
            data.GetProperty("project").GetString() != root || data.GetProperty("projectId").GetString() != id ||
            data.GetProperty("fingerprint").GetString() != fingerprint || data.GetProperty("scripts").GetInt32() != yarn.Count ||
            data.GetProperty("problems").GetArrayLength() != 0)
            throw new InvalidDataException("st-assets/3 · 작품과 재생본 지문 또는 판독 오류를 확인하세요.");

        var result = new List<Use>();
        foreach (var use in data.GetProperty("uses").EnumerateArray())
        {
            string file = Required(use, "file");
            if (!yarn.Contains(file)) throw new InvalidDataException($"st-assets/3 · 대본 경로 오류 · {file}");
            string location = $"{file} · {use.GetProperty("scene").GetString()} · {use.GetProperty("line").GetString()} · {Required(use, "command")}";
            var catalog = Required(use, "catalog");
            var resolved = use.GetProperty("resolved");
            var key = resolved.ValueKind == JsonValueKind.Null ? null : Canonical(resolved);
            AssetKind? expected = catalog switch
            {
                "background" => AssetKind.Background, "cutin_panel" => AssetKind.CutInPanel,
                "popup" => AssetKind.Popup, "bgm" or "sfx" or "voice" => AssetKind.Audio,
                "face" => AssetKind.Portrait, _ => null
            };
            if (key?.Kind != expected) throw new InvalidDataException($"{location} · {catalog} 참조를 확정하지 못했습니다.");
            result.Add(new(catalog, Required(use, "name"), location, key));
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
