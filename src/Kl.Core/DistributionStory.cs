using Ked.AssetKeys;
using System.Text.Json;

namespace Kl.Core;

// 프로젝트의 재생본에서 정적인 참조만 찾는다. 동적 참조는 검토 시 추가 재료를 포함할 수 있다.
internal sealed class DistributionStory(string root)
{
    internal HashSet<string> Music { get; } = new(StringComparer.OrdinalIgnoreCase);
    internal HashSet<string> Chapters { get; } = new(StringComparer.Ordinal);
    internal bool ForDistribution { get; init; }
    internal HashSet<string> Media { get; } = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _nodes = new(StringComparer.Ordinal);
    private readonly HashSet<string> _calls = new(StringComparer.Ordinal);
    private readonly HashSet<string> _lines = new(StringComparer.Ordinal);
    private readonly HashSet<string> _motions = new(StringComparer.Ordinal);
    private readonly HashSet<string> _emojis = new(StringComparer.Ordinal);
    private readonly Dictionary<AssetKey, string> _assets = [];
    private readonly HashSet<string> _characters = new(StringComparer.Ordinal);
    internal AssetIndex Index { get; private set; } = new([]);
    internal SortedSet<string> Files { get; } = new(StringComparer.Ordinal);
    internal SortedSet<string> Warnings { get; } = new(StringComparer.Ordinal);
    internal int Episodes { get; private set; }
    internal int Lines => _lines.Count;

    internal static IEnumerable<string> Walk(string root, string path)
    {
        string folder = ContentUnit.Resolve(root, path);
        if (!Directory.Exists(folder)) yield break;
        foreach (var entry in Directory.EnumerateFileSystemEntries(folder).Order(StringComparer.Ordinal))
        {
            string name = Path.GetFileName(entry);
            ContentUnit.RejectLink(entry);
            if (name.StartsWith('.')) continue;
            if (path == "assets" && KedProject.AssetKindFolderNames.Contains(name, StringComparer.OrdinalIgnoreCase)
                && !KedProject.AssetKindFolderNames.Contains(name))
                throw new InvalidDataException($"에셋 종류 폴더는 소문자를 사용하세요 · {name}");
            if (Directory.Exists(entry))
            {
                foreach (var child in Walk(root, path + "/" + name)) yield return child;
            }
            else yield return path + "/" + name;
        }
    }

    private JsonDocument Json(string relative)
    {
        using var stream = File.OpenRead(ContentUnit.Resolve(root, relative));
        return JsonDocument.Parse(stream, new JsonDocumentOptions { AllowDuplicateProperties = false });
    }

    internal bool ContainsLine(string id) => _lines.Contains(id);

    private sealed record ScriptIndex(string Format, string StartChapterId, string[] Chapters);
    private readonly HashSet<string> _episodeIds = new(StringComparer.Ordinal);

    internal void InspectIndexed(bool allAssets = false)
    {
        const string index = "game/script/index.json";
        using var stream = File.OpenRead(ContentUnit.Resolve(root, index));
        var list = JsonSerializer.Deserialize<ScriptIndex>(stream, ContractJson.Options);
        if (list is not { Format: "ked-script/1", Chapters.Length: > 0 } ||
            list.Chapters.Any(name => string.IsNullOrWhiteSpace(name) ||
                !name.EndsWith(KedProject.ProgressionSuffix, StringComparison.Ordinal)) ||
            list.Chapters.Distinct(StringComparer.Ordinal).Count() != list.Chapters.Length)
            throw new InvalidDataException($"{index} · 재생 목차와 중복 항목을 확인하세요.");
        var expected = list.Chapters.Select(name => "game/script/" + name).ToHashSet(StringComparer.Ordinal);
        var actual = Walk(root, KedProject.ScriptFolder)
            .Where(path => path.EndsWith(KedProject.ProgressionSuffix, StringComparison.OrdinalIgnoreCase));
        if (!expected.SetEquals(actual))
            throw new InvalidDataException($"{index} · 목차와 실제 진행 파일이 다릅니다.");
        Inspect(allAssets);
        Files.Add(index);
        if (!Chapters.Contains(list.StartChapterId))
            throw new InvalidDataException($"{index} · 시작 챕터가 없습니다.");
    }

    private void Inspect(bool allAssets)
    {
        string folder = KedProject.ScriptFolder;
        foreach (string file in Walk(root, folder))
            if (file.EndsWith(".yarn", StringComparison.OrdinalIgnoreCase) ||
                file.EndsWith(KedProject.ProgressionSuffix, StringComparison.OrdinalIgnoreCase) ||
                file.EndsWith(".motions.json", StringComparison.OrdinalIgnoreCase)) Files.Add(file);
        foreach (var name in new[] { "game/motions.json", "game/emojis.json" })
            if (File.Exists(ContentUnit.Resolve(root, name))) Files.Add(name);

        var scripts = Files.Where(f => !f.EndsWith(".motions.json", StringComparison.OrdinalIgnoreCase)
            && f.StartsWith("game/script/", StringComparison.Ordinal)).Append("game/script/index.json").ToArray();
        var manifest = KedProject.Parse(File.ReadAllBytes(ContentUnit.Resolve(root, KedProject.FileName)));
        var before = ScriptReferences.Fingerprint(root, scripts);
        foreach (string file in Files)
        {
            if (file.EndsWith(".yarn", StringComparison.OrdinalIgnoreCase)) ReadYarn(file);
            else if (file.EndsWith(KedProject.ProgressionSuffix, StringComparison.OrdinalIgnoreCase)) ReadChapter(file);
            else
            {
                using var data = Json(file);
                bool emoji = file == "game/emojis.json";
                foreach (var entry in data.RootElement.GetProperty(emoji ? "emojis" : "motions").EnumerateArray())
                {
                    string name = Text(entry, "name");
                    (emoji ? _emojis : _motions).Add(name);
                    if (emoji)
                        foreach (var key in EmojiImages(entry)) _assets.TryAdd(key, file + " · " + name);
                }
            }
        }
        if (Episodes == 0 || _nodes.Count == 0) throw new InvalidDataException("진행 파일과 합성된 대본을 먼저 준비하세요.");
        foreach (string node in _calls)
            if (!_nodes.Contains(node)) throw new InvalidDataException($"연결된 Yarn 노드를 찾을 수 없습니다 · {node}");

        if (manifest.Template.Id == "ked-template-cycle") TemplateContent.CheckSchedule(root, Chapters);
        foreach (var use in ScriptReferences.Read(root, manifest, scripts, before))
        {
            if (use.Key is { } key)
            {
                _assets.TryAdd(key, use.Location);
                if (use.Catalog == "bgm") Music.Add(key.Value);
            }
            if (use.Catalog == "character")
                _characters.Add(ProjectAssets.Actor(use.Name));
            if (use.Catalog == "motion" && !_motions.Contains(use.Name) ||
                use.Catalog == "emoji" && !_emojis.Contains(use.Name))
                throw new InvalidDataException($"{use.Location} · {use.Catalog} 정의가 없습니다 · {use.Name}");
        }
        try { TemplateAssets(manifest.Template.Id); }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or InvalidDataException)
        {
            throw new InvalidDataException($"game/template-assets.json · 선언을 확인하세요 · {e.Message}", e);
        }
        var files = Walk(root, "assets").ToArray();
        Index = ProjectAssets.Index(files);
        var absent = _assets.Where(pair => Index.Resolve(pair.Key) == null).Take(5).ToArray();
        if (absent.Length != 0)
        {
            var details = absent.Select(p => $"{p.Value} · {p.Key.Kind} {p.Key.Value}");
            var missing = new InvalidDataException("참조한 파일이 없습니다. 키와 파일을 확인하세요 · " + string.Join(", ", details));
            missing.Data["MissingAssets"] = absent.Select(p => p.Key.NewProjectPath()).ToArray();
            throw missing;
        }
        foreach (var key in _assets.Keys)
        {
            Files.Add(Index.Resolve(key)!);
            if (key.Kind == AssetKind.Portrait) _characters.Add(key.Value.Split('/')[0]);
        }
        var found = new HashSet<string>(StringComparer.Ordinal);
        foreach (var file in files)
        {
            if (ForDistribution && (file.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ||
                file.EndsWith(".wav", StringComparison.OrdinalIgnoreCase))) Media.Add(file);
            bool portrait = file.Split('/') is ["assets", "portraits", _, ..];
            bool metadata = portrait && file.Split('/') is [_, _, _, "character.json"];
            var kind = ProjectAssets.Kind(file);
            if (kind == null && !metadata) continue;
            if (portrait)
            {
                var actor = ProjectAssets.Actor(file.Split('/')[2]);
                if (!allAssets && !_characters.Contains(actor)) continue;
                if (!metadata) found.Add(actor);
            }
            else if (!allAssets && !Files.Contains(file)) continue;
            if (metadata)
            {
                using var settings = Json(file);
                if (settings.RootElement.ValueKind != JsonValueKind.Object) throw new InvalidDataException(file);
            }
            else CastingMedia.Check(root, new(kind == AssetKind.Audio ? CastingKind.Music : CastingKind.Background, file, file));
            Files.Add(file);
        }
        foreach (string name in _characters.Except(found))
            throw new InvalidDataException($"캐릭터 그림이 없습니다 · {name}");
    }

    private void TemplateAssets(string id)
    {
        const string path = "game/template-assets.json";
        foreach (var key in DeclaredAssets(id))
        {
            _assets.TryAdd(key, path);
            if (key.Kind == AssetKind.Audio) Music.Add(key.Value);
        }
        Files.Add(path);
    }

    internal IEnumerable<AssetKey> DeclaredAssets(string id)
    {
        const string path = "game/template-assets.json";
        using var doc = Json(path);
        var data = doc.RootElement;
        if (Text(data, "format") != "ked-template-assets/1" || Text(data, "templateId") != id)
            throw new InvalidDataException($"{path} · 템플릿 ID와 선언 형식을 확인하세요.");
        var seen = new HashSet<AssetKey>();
        foreach (var entry in data.GetProperty("assets").EnumerateArray())
        {
            var key = ScriptReferences.Canonical(entry);
            if (!seen.Add(key)) throw new InvalidDataException($"{path} · 중복 키 · {key.Value}");
            yield return key;
        }
    }

    internal IEnumerable<(AssetKey Key, string Name)> DeclaredEmojiImages()
    {
        const string path = "game/emojis.json";
        if (!File.Exists(ContentUnit.Resolve(root, path))) yield break;
        using var doc = Json(path);
        foreach (var entry in doc.RootElement.GetProperty("emojis").EnumerateArray())
        foreach (var image in EmojiImages(entry))
            yield return (image, Text(entry, "name"));
    }

    private static IEnumerable<AssetKey> EmojiImages(JsonElement entry)
    {
        if (entry.TryGetProperty("rigs", out var rigs))
            foreach (var rig in rigs.EnumerateArray())
                if (rig.TryGetProperty("sprite", out var sprite) && sprite.GetString() is { Length: > 0 } key)
                    yield return ProjectAssets.Parse(AssetKind.EmojiImage, key);
        if (!entry.TryGetProperty("clips", out var clips)) yield break;
        foreach (var clip in clips.EnumerateArray())
        foreach (var track in clip.GetProperty("tracks").EnumerateArray())
            if (Text(track, "channel") == "sprite")
                foreach (var frame in track.GetProperty("keys").EnumerateArray())
                    yield return ProjectAssets.Parse(AssetKind.EmojiImage, Text(frame, "s"));
    }

    private static string Text(JsonElement obj, string key) =>
        obj.GetProperty(key).GetString() is { Length: > 0 } text ? text : throw new InvalidDataException($"값이 비어 있습니다 · {key}");

    private void ReadChapter(string file)
    {
        using var doc = Json(file);
        var chapter = doc.RootElement;
        string key = Text(chapter, "ChapterId");
        if (key.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('_' or '-')) ||
            file != $"game/script/{key}{KedProject.ProgressionSuffix}")
            throw new InvalidDataException($"{file} · ChapterId와 파일 이름이 다릅니다.");
        Chapters.Add(key);
        string start = Text(chapter, "StartEpisodeId");
        Dictionary<string, string[]> graph = new(StringComparer.Ordinal);
        foreach (var node in chapter.GetProperty("Nodes").EnumerateArray())
        {
            string id = Text(node, "EpisodeId");
            if (!_episodeIds.Add(id)) throw new InvalidDataException($"중복 에피소드 · {id}");
            _calls.Add(Text(node, "DialogueEntryId"));
            if (node.GetProperty("NextOptions").ValueKind != JsonValueKind.Array)
                throw new InvalidDataException($"{file} · 분기 목록을 확인하세요.");
            var targets = node.GetProperty("NextOptions").EnumerateArray().Select(o => Text(o, "TargetEpisodeId")).ToArray();
            if (!graph.TryAdd(id, targets)) throw new InvalidDataException($"중복 에피소드 · {id}");
        }
        foreach (var target in graph.Values.SelectMany(t => t).Append(start))
            if (!graph.ContainsKey(target)) throw new InvalidDataException($"분기 대상이 없습니다 · {target}");
        Stack<string> pending = new([start]);
        HashSet<string> visited = new(StringComparer.Ordinal);
        while (pending.TryPop(out var current))
            if (visited.Add(current)) foreach (var next in graph[current]) pending.Push(next);
        foreach (var id in graph.Keys.Except(visited)) Warnings.Add($"시작점에서 연결되지 않은 에피소드 · {id}");
        Episodes += graph.Count;
    }

    // Director는 빈 대사도 연출할 수 있게 본문으로 U+00A0을 내보낸다.
    // 들여쓰기만 제거해야 실제 본문과 본문 없이 적힌 태그를 구분할 수 있다.
    internal static string DialogueText(string raw) => raw.TrimStart(' ', '\t').TrimEnd();

    private static string? LineId(string line)
    {
        int tag = line.LastIndexOf(" #line:", StringComparison.Ordinal);
        return tag < 0 ? null : line[(tag + 7)..].Split(' ')[0];
    }

    // 자막에는 대화창이 없다. 이름이 있는 일반 대사를 우선하고 독백도 허용한다.
    internal static string? DialogueExample(string root)
    {
        string? fallback = null;
        foreach (var file in Walk(root, KedProject.ScriptFolder))
        {
            if (!file.EndsWith(".yarn", StringComparison.OrdinalIgnoreCase)) continue;
            foreach (var raw in File.ReadLines(ContentUnit.Resolve(root, file)))
            {
                var line = DialogueText(raw);
                if (line.StartsWith("//", StringComparison.Ordinal) || line.StartsWith("<<", StringComparison.Ordinal) ||
                    line.StartsWith("->", StringComparison.Ordinal) || line.Contains("#caption", StringComparison.Ordinal) ||
                    LineId(line) is not { Length: > 0 and <= 507 } id || id.Any(char.IsWhiteSpace)) continue;
                int colon = line.IndexOf(':');
                if (colon > 0 && colon < line.IndexOf('#') && char.IsLetter(line[0])) return id;
                fallback ??= id;
            }
        }
        return fallback;
    }

    // Player는 줄 ID만 받으므로 다른 이야기의 같은 ID에도 잘못 이동하지 않게 한다.
    internal static bool HasUniqueLine(ProjectView project, string id)
    {
        bool found = false;
        foreach (string file in Walk(project.Folder, KedProject.ScriptFolder))
        {
            if (!file.EndsWith(".yarn", StringComparison.OrdinalIgnoreCase)) continue;
            foreach (var raw in File.ReadLines(ContentUnit.Resolve(project.Folder, file)))
            {
                var line = DialogueText(raw);
                if (line.StartsWith("//", StringComparison.Ordinal) || LineId(line) != id) continue;
                if (found || !file.StartsWith("game/script/", StringComparison.Ordinal)) return false;
                found = true;
            }
        }
        return found;
    }

    private void ReadYarn(string file)
    {
        bool inNode = false;
        foreach (string raw in File.ReadLines(ContentUnit.Resolve(root, file)))
        {
            string line = raw.Trim();
            if (line.StartsWith("//", StringComparison.Ordinal)) continue;
            if (line.StartsWith("title:", StringComparison.Ordinal))
            {
                string name = line[6..].Trim();
                if (inNode || name.Length == 0 || !_nodes.Add(name))
                    throw new InvalidDataException($"Yarn 노드가 겹치거나 닫히지 않았습니다 · {file} · {name}");
                inNode = true;
            }
            if (line == "===") inNode = false;
            if (LineId(DialogueText(raw)) is { } id && !_lines.Add(id))
                throw new InvalidDataException($"대사 ID가 중복됩니다 · {id}");
        }
        if (inNode) throw new InvalidDataException($"Yarn 노드가 닫히지 않았습니다 · {file}");
    }
}
