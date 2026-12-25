namespace Kl.Core;

/// <summary>같은 볼륨에서 검증을 끝내고 원본이 그대로인 파일만 교체한다. 중간 실패 시 역순으로 복원한다.</summary>
internal sealed class CastingBatch : IDisposable
{
    private readonly List<(string? Source, string Target, string? OldHash)> _writes = [];
    private bool _keep;
    public string Root { get; }

    internal CastingBatch(string project)
    {
        RequireRecovered(project);
        var folder = Path.Combine(project,".ked");
        ContentUnit.RejectLink(folder);
        Root = Directory.CreateDirectory(Path.Combine(folder,Guid.NewGuid().ToString("N"))).FullName;
    }

    internal void Add(string path, string destination, string? oldHash = null)
        => _writes.Add((path, destination, oldHash));

    internal void Remove(string destination, string oldHash) => _writes.Add((null, destination, oldHash));

    internal static string? Fingerprint(string path)
    {
        ContentUnit.RejectLink(path);
        return File.Exists(path) ? CastingFile.Hash(File.ReadAllBytes(path)) : null;
    }

    internal static void RequireRecovered(string project)
    {
        var local = Path.Combine(project,".ked");
        ContentUnit.RejectLink(local);
        if (!Directory.Exists(local)) return;
        foreach (var folder in Directory.EnumerateDirectories(local))
        {
            ContentUnit.RejectLink(folder);
            if (Path.GetFileName(folder) is "tools-compose" or "director-recovery" || File.Exists(Path.Combine(folder,"pending.json")))
                throw new InvalidDataException($"이전 저장이 중단되었습니다. 원본과 복구 자료를 확인하세요. 복구 자료 · {folder}");
        }
    }

    internal void Commit()
    {
        // 원본 교체 전 같은 볼륨에 복구용 파일 이름과 기준 지문을 먼저 확정한다.
        var backups = _writes.Select(_ => Guid.NewGuid().ToString("N")).ToArray();
        string journal = Path.Combine(Root,"pending.json");
        using (var output = new FileStream(journal, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            System.Text.Json.JsonSerializer.Serialize(output, _writes.Select((w,i) => new
            {
                w.Target, w.OldHash, Backup = backups[i],
                NewHash = w.Source != null && File.Exists(w.Source) ? Fingerprint(w.Source) : null
            }));
            output.Flush(true);
        }
        int index = 0;
        Stack<Action> undo = new();
        try
        {
            foreach (var (source, target, oldHash) in _writes)
            {
                var backup = Path.Combine(Root, backups[index++]);
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                if (oldHash != null)
                {
                    if (Fingerprint(target) != oldHash) throw new IOException($"작업 중 파일이 바뀌었습니다. {target}");

                    if (source == null) File.Move(target, backup);
                    else File.Replace(source, target, backup);
                    undo.Push(() => File.Move(backup, target, overwrite: true));
                }
                else if (source == null) throw new InvalidOperationException("복구 기준이 없습니다.");
                else if (Directory.Exists(source))
                {
                    Directory.Move(source, target);
                    undo.Push(() => Directory.Move(target, source));
                }
                else
                {
                    File.Move(source, target);
                    undo.Push(() => File.Move(target, source));
                }
            }
            File.Move(journal, Path.Combine(Root,"committed.json"));
        }
        catch
        {
            List<string> errors = [];
            while (undo.TryPop(out var restore))
            {
                try { restore(); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { errors.Add(e.Message); }
            }
            if (errors.Count > 0)
            {
                _keep = true;
                throw new IOException($"복구하지 못한 파일이 있습니다. {Root} · {string.Join(" · ", errors)}");
            }
            throw;
        }
    }

    public void Dispose()
    {
        if (!_keep && Directory.Exists(Root)) Directory.Delete(Root, recursive: true);
    }
}
