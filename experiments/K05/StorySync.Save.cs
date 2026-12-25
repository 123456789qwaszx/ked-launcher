using System.Text.Json;

namespace Kl.Core;

public sealed record StageCheck(string[] Conflicts, string? Comparison, string[] Reviews);
public sealed record SyncResult(bool Saved, string Message, string? Confirmation = null);

public sealed partial class StorySync
{
    private string _version;
    private string _writerVersion;
    private string? _lastLedger;
    private (string Code, string Snapshot, string Id, string Text, string[] Names)? _offer;

    public bool Changed => _opened != Digest(Snapshot(_root));

    // 연출 창에서 합성한 뒤에도 열린 Director의 원고가 유효한지 판별한다.
    // 원고, 내보낸 대사, 분기, 연출 보관소와 파일 목록은 처음 연 그대로여야 한다.
    private string WriterVersion(SortedDictionary<string, string> files)
    {
        string stage = Manuscript + "/staging/";
        bool Output(string path) => path.EndsWith(".yarn", StringComparison.Ordinal) &&
            !path.EndsWith(".retired.yarn", StringComparison.Ordinal) &&
            path.StartsWith(Game + "/", StringComparison.Ordinal);
        // 첫 연출은 기존 게임 대본과 같은 이름의 staging 파일을 만든다.
        // 짝이 없는 파일, 보관소, 설정은 여전히 변경으로 취급한다.
        bool Paired(string path) => path.StartsWith(stage, StringComparison.Ordinal) &&
            Output(Game + "/" + path[stage.Length..]) && files.ContainsKey(Game + "/" + path[stage.Length..]);
        return CastingFile.Hash(JsonSerializer.SerializeToUtf8Bytes(files
            .Where(p => p.Key != Receipt && p.Key != Ledger && !Paired(p.Key))
            .Select(p => new { p.Key, Hash = Output(p.Key) ? null : p.Value })));
    }

    public SyncResult Save(string id, string text, string? confirmation, Action<string> export,
        Func<string, StageCheck> compose)
    {
        var before = Snapshot(_root);
        if (Digest(before, sourceOnly: true) != _version)
        {
            // 명시적 저장에서만 최신 연출을 사본에 들인다. 게임 실행·배포는 새 합성까지 계속 보류한다.
            if (!before.TryGetValue(Ledger, out var ledger) || ledger == _lastLedger || WriterVersion(before) != _writerVersion)
                throw new InvalidDataException("외부에서 원고 또는 연출이 바뀌었습니다. 입력을 보관하고 원본을 다시 여세요.");
            CheckLedger(_root, KedProject.StoryFolderName, PathOf(_root, Ledger));
            foreach (string file in before.Keys.Where(k => k.StartsWith(Game + "/", StringComparison.Ordinal) && k.EndsWith(".yarn")))
                if (!before.ContainsKey($"{Manuscript}/staging/{file[(Game.Length + 1)..]}"))
                    throw new InvalidDataException("연출 파일이 없습니다. 원본과 합성 기록을 확인하세요.");
        }
        using var batch = new CastingBatch(_root);
        string copy = Path.Combine(batch.Root, "copy");
        foreach (var file in before.Keys)
        {
            var to = PathOf(copy, file);
            Directory.CreateDirectory(Path.GetDirectoryName(to)!);
            File.Copy(PathOf(_root, file), to);
        }
        if (!before.SequenceEqual(Snapshot(copy))) throw new IOException("사본을 만드는 동안 원본이 바뀌었습니다.");
        export(copy);
        string? backup = null;
        var offer = _offer;
        _offer = null;
        if (confirmation != null)
        {
            if (offer is not { } seen || confirmation != seen.Code || seen.Id != id || seen.Text != text ||
                Digest(before) != seen.Snapshot)
                throw new InvalidDataException("비교 후 내용이 바뀌었습니다. 다시 비교하세요.");
            backup = $".ked-backup-{Guid.NewGuid():N}";
            var folder = Directory.CreateDirectory(Path.Combine(batch.Root, "backup")).FullName;
            File.WriteAllText(Path.Combine(folder, ".gitignore"), "*\n");
            foreach (var name in seen.Names)
            {
                ContentUnit.CheckPath(name);
                if (name.Contains('/') || !name.EndsWith(".yarn")) throw new InvalidDataException("잘못된 백업 대상입니다.");
                var file = Game + "/" + name;
                var source = PathOf(copy, file);
                if (CastingBatch.Fingerprint(source) != before[file]) throw new IOException("백업 대상이 바뀌었습니다.");
                File.Move(source, Path.Combine(folder, name));
            }
            batch.Add(folder, Path.Combine(_root, backup));
        }

        var check = compose(copy);
        if (check.Conflicts.Length > 0)
        {
            string code = Guid.NewGuid().ToString("N");
            _offer = (code, Digest(before), id, text, check.Conflicts);
            return new(false, "게임 수동 변경 · 미반영 · 원본을 백업한 뒤 다시 합성할 수 있습니다.\n" + check.Comparison, code);
        }

        var after = Snapshot(copy);
        var gameFiles = before.Keys.Where(k => k.StartsWith(Game + "/", StringComparison.Ordinal)).ToArray();
        foreach (var file in gameFiles.Where(k => k.EndsWith(KedProject.ProgressionSuffix)))
            if (after.GetValueOrDefault($"{Manuscript}/exported/{Path.GetFileName(file)}") != before[file])
                throw new InvalidDataException("분기 진행이 바뀌었습니다. 독립판에서 구조를 확인하세요.");
        bool Staged(string k) => k.StartsWith(Manuscript + "/staging/", StringComparison.Ordinal) && k.EndsWith(".yarn");
        bool Archive(string k) => Staged(k) && k.EndsWith(".retired.yarn");
        var removed = before.Keys.Except(after.Keys).ToArray();
        if (removed.Any(k => !Archive(k)) || after.Keys.Except(before.Keys).Any(k => k != Ledger && !Archive(k)))
            throw new InvalidDataException("파일 구성이 바뀌었습니다. 독립판에서 원고와 연출 보관소를 확인하세요.");

        if (after.ContainsKey(Ledger)) CheckLedger(copy, KedProject.StoryFolderName, PathOf(copy, Ledger));
        var inspection = new DistributionStory(copy, KedProject.StoryFolderName);
        inspection.Inspect(false, _root);
        if (!inspection.ContainsLine(id)) throw new InvalidDataException("합성본에 선택한 줄이 없습니다.");
        if (inspection.Warnings.Any()) throw new InvalidDataException(inspection.Warnings.First());
        if (!before.SequenceEqual(Snapshot(_root))) throw new IOException("검사 중 작품이 바뀌었습니다. 다시 확인하세요.");

        foreach (var file in removed) batch.Remove(PathOf(_root, file), before[file]);
        foreach (var (name, hash) in after.OrderBy(p => p.Key.StartsWith(Game + "/", StringComparison.Ordinal)))
        {
            if (before.GetValueOrDefault(name) == hash) continue;
            if (name != Ledger && !Staged(name) && !name.StartsWith(Manuscript + "/story/", StringComparison.Ordinal)
                && !name.StartsWith(Manuscript + "/exported/yarn/", StringComparison.Ordinal)
                && !(name.StartsWith(Game + "/", StringComparison.Ordinal) && name.EndsWith(".yarn")))
                throw new InvalidDataException($"대사 외의 파일이 바뀌었습니다 · {Path.GetFileName(name)}");
            batch.Add(PathOf(copy, name), PathOf(_root, name), before.GetValueOrDefault(name));
        }
        File.WriteAllBytes(PathOf(copy, Receipt), JsonSerializer.SerializeToUtf8Bytes(Digest(after)));
        batch.Add(PathOf(copy, Receipt), PathOf(_root, Receipt), before.GetValueOrDefault(Receipt));
        batch.Commit();
        _version = Digest(after, sourceOnly: true);
        _writerVersion = WriterVersion(after);
        _lastLedger = after.GetValueOrDefault(Ledger);
        _opened = Digest(after);
        return new(true, $"{id} · 저장·합성 완료" +
            (backup == null ? "" : $" · 원본 백업 {backup}") +
            (check.Reviews.Length == 0 ? "" : $" · 연출 기준 문구 재검토 {check.Reviews.Length}줄"));
    }
}
