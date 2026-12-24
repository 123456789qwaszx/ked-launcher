using System.Text.Json;

namespace Kl.Core;

public sealed partial class StorySync
{
    private readonly string _root;
    private readonly string _story;
    private string Manuscript => $"stories/{_story}";
    private string Game => $"game/story/{_story}";
    private string Receipt => $"{Manuscript}/.ked-sync.json";
    private string Ledger => $"{Manuscript}/staging/.composed.json";
    private string _opened;
    public StorySync(string root, string story)
    {
        ContentUnit.CheckPath(story);
        if (story.Contains('/')) throw new InvalidDataException("이야기를 다시 선택하세요.");
        _root = root;
        _story = story;
        var snapshot = Snapshot(root);
#if K05_MODULES
        _version = Digest(snapshot, sourceOnly: true);
        _writerVersion = WriterVersion(snapshot);
        _lastLedger = snapshot.GetValueOrDefault(Ledger);
#endif
        _opened = Digest(snapshot);
    }

    private static string PathOf(string root, string file)
    {
        int split = file.LastIndexOf('/');
        if (split < 0 || file[split + 1] != '.') return ContentUnit.Resolve(root, file);
        string path = Path.Combine(ContentUnit.Resolve(root, file[..split]), file[(split + 1)..]);
        ContentUnit.RejectLink(path);
        return path;
    }

    private SortedDictionary<string, string> Snapshot(string root)
    {
        var result = new SortedDictionary<string, string>(StringComparer.Ordinal);
        var paths = DistributionStory.Walk(root, Manuscript).Concat(DistributionStory.Walk(root, Game))
            .Concat([KedProject.FileName, "game/motions.json", "game/emojis.json", Ledger, Receipt,
                $"{Manuscript}/exported/.delivered.json"]);
        foreach (string path in paths)
        {
            if (!path.EndsWith(".json", StringComparison.OrdinalIgnoreCase) &&
                !path.EndsWith(".yarn", StringComparison.OrdinalIgnoreCase)) continue;
            if (CastingBatch.Fingerprint(PathOf(root, path)) is { } hash) result.Add(path, hash);
        }
        return result;
    }

    private string Digest(SortedDictionary<string, string> files, bool sourceOnly = false)
        => CastingFile.Hash(JsonSerializer.SerializeToUtf8Bytes(files.Where(f => f.Key != Receipt &&
            !(sourceOnly && f.Key.StartsWith(Game + "/", StringComparison.Ordinal) && f.Key.EndsWith(".yarn")))));

    // 원본과 일치하는 임시 사본에서 이름만 변경한 직후에 호출한다.
    internal static void RenameCopy(string root, string story)
    {
        string stamp = PathOf(root, $"stories/{story}/.ked-sync.json");
        if (File.Exists(stamp))
            File.WriteAllBytes(stamp, JsonSerializer.SerializeToUtf8Bytes(new StorySync(root, story)._opened));
    }

    internal static void CheckCurrent(string root, string story)
    {
        ContentUnit.CheckPath(story);
        if (story.Contains('/')) throw new InvalidDataException("이야기를 다시 선택하세요.");
        string stamp = PathOf(root, $"stories/{story}/.ked-sync.json");
        string ledger = PathOf(root, $"stories/{story}/staging/.composed.json");
        if (File.Exists(stamp))
        {
            if (JsonSerializer.Deserialize<string>(File.ReadAllBytes(stamp)) != new StorySync(root, story)._opened)
                throw new InvalidDataException("원고 또는 게임이 마지막 합성 뒤 바뀌었습니다. 다시 확인하고 저장·합성하세요.");
        }
        else if (File.Exists(ledger)) CheckLedger(root, story, ledger);
    }

    private static void CheckLedger(string root, string story, string ledger)
    {
        using var data = JsonDocument.Parse(File.ReadAllBytes(ledger));
        if (data.RootElement.ValueKind != JsonValueKind.Object || !data.RootElement.TryGetProperty("files", out var files)
            || files.ValueKind != JsonValueKind.Object) throw new InvalidDataException("합성 기록을 확인하세요.");
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in files.EnumerateObject())
        {
            ContentUnit.CheckPath(entry.Name);
            if (entry.Name.Contains('/') || entry.Value.ValueKind != JsonValueKind.String || !names.Add(entry.Name)
                || !string.Equals(entry.Value.GetString(), CastingBatch.Fingerprint(
                    ContentUnit.Resolve(root, $"game/story/{story}/{entry.Name}")), StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("게임 Yarn과 합성 기록이 다릅니다. 비교 후 다시 합성하세요.");
        }
        if (!names.SetEquals(DistributionStory.Walk(root, $"game/story/{story}")
            .Where(p => p.EndsWith(".yarn")).Select(p => Path.GetFileName(p))))
            throw new InvalidDataException("게임 Yarn 목록이 합성 기록과 다릅니다.");
    }
}
