using System.Text.Json;

namespace Kl.Core;

public sealed partial class StorySync
{
    private readonly string _root;
    private const string Manuscript = KedProject.StoryFolderName;
    private const string Game = KedProject.ScriptFolder;
    private string Receipt => $"{Manuscript}/.ked-sync.json";
    private string Ledger => $"{Manuscript}/staging/.composed.json";
    private string _opened;
    public StorySync(string root)
    {
        _root = root;
        var snapshot = Snapshot(root);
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
    internal static void RenameCopy(string root)
    {
        string stamp = PathOf(root, "story/.ked-sync.json");
        if (File.Exists(stamp))
            File.WriteAllBytes(stamp, JsonSerializer.SerializeToUtf8Bytes(new StorySync(root)._opened));
    }

    internal static void CheckCurrent(string root, bool allowPendingStaging = false)
    {
        string script = ContentUnit.Resolve(root, Game);
        if (Directory.Exists(script) && Directory.EnumerateFiles(script).Any(KedProject.IsRetiredYarn))
            throw new InvalidDataException("game/script에 보관용 연출 파일(.retired.yarn)이 있습니다. 재생 폴더 밖으로 옮기세요.");
        string stamp = PathOf(root, "story/.ked-sync.json");
        string ledger = PathOf(root, "story/staging/.composed.json");
        if (File.Exists(stamp))
        {
            var sync = new StorySync(root);
            var expected = JsonSerializer.Deserialize<string>(File.ReadAllBytes(stamp));
            if (expected != sync._opened)
            {
                if (!sync.OnlyStagingChanged(expected))
                    throw new InvalidDataException("원고 또는 게임이 마지막 합성 뒤 바뀌었습니다. 원본과 출력 파일을 확인하세요.");
                if (!allowPendingStaging)
                    throw new InvalidDataException("연출이 아직 반영되지 않았습니다. 작업 공간을 열어 완본을 확인하세요.");
            }
        }
        else if (File.Exists(ledger)) CheckLedger(root, ledger);
    }

    // Workbench may repair a pending Tools edit before starting Player. All other
    // consumers (play, export, copy) still require the exact published receipt.
    private bool OnlyStagingChanged(string? expected)
    {
        static bool Staged(string key) => key.StartsWith("story/staging/", StringComparison.Ordinal) &&
            key.EndsWith(".yarn", StringComparison.OrdinalIgnoreCase) && !KedProject.IsRetiredYarn(key);
        var prior = Snapshot(_root);
        if (!prior.ContainsKey("story/exported/.delivered.json") || !prior.Keys.Any(Staged)) return false;
        foreach (var key in prior.Keys.Where(Staged).ToArray())
        {
            if (!prior.ContainsKey(Ledger)) prior.Remove(key);
            else if (prior.TryGetValue(Game + "/" + Path.GetFileName(key), out var hash)) prior[key] = hash;
            else return false;
        }
        if (Digest(prior) == expected) return true;
        // A reviewed command can retain wording older than the exported dialogue.
        var basis = PathOf(_root, "story/.ked-stage-basis.json");
        if (!File.Exists(basis)) return false;
        var hashes = JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllBytes(basis));
        if (hashes == null || !hashes.Keys.All(Staged)) return false;
        foreach (var key in prior.Keys.Where(Staged).ToArray()) prior.Remove(key);
        foreach (var (key, hash) in hashes) prior[key] = hash;
        return Digest(prior) == expected;
    }

    private static void CheckLedger(string root, string ledger)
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
                    ContentUnit.Resolve(root, $"game/script/{entry.Name}")), StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("게임 Yarn과 합성 기록이 다릅니다. 비교 후 다시 합성하세요.");
        }
        if (!names.SetEquals(DistributionStory.Walk(root, $"game/script")
            .Where(p => p.EndsWith(".yarn")).Select(p => Path.GetFileName(p))))
            throw new InvalidDataException("게임 Yarn 목록이 합성 기록과 다릅니다.");
    }
}
