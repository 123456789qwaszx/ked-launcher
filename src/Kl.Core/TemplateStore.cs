using System.IO.Compression;
using System.Security.Cryptography;

namespace Kl.Core;

// 폴더와 ZIP을 동일한 파일 집합으로 검사한다. 원본에 쓰거나 링크를 따라가지 않는다.
internal sealed class TemplateStore(LauncherPaths paths, ToolVersion launcher)
{
    // 도구 모음이 같은 작품을 주기적으로 표시한다. 짧은 표시 캐시는 실행과 복사·배포 검사에서 사용하지 않는다.
    private readonly Lock _gate = new();
    private (string Folder, long At, InstalledTemplate Game)? _display;
    private readonly Dictionary<string, string> _failedFiles = new(StringComparer.OrdinalIgnoreCase);

    private const string Stage = ".incoming-";
    private const string Backup = ".repair-";
    internal string Root => ContentUnit.Resolve(paths.Root, "templates");
    internal string Folder(string id, string version)
    {
        if (!TemplateBinding.ValidId(id) || !ToolVersion.TryParse(version, out _))
            throw new InvalidDataException("게임과 버전을 확인하세요.");
        return ContentUnit.Resolve(Root, id + "/" + version);
    }

    private sealed record Source(long Size, Func<Stream> Open);

    private static Dictionary<string, Source> Inventory(string source, ZipArchive? zip, CancellationToken token)
    {
        var files = new Dictionary<string, Source>(StringComparer.Ordinal);
        var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var directories = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void Add(string path, Source? file)
        {
            token.ThrowIfCancellationRequested();
            TemplateManifest.CheckPath(path);
            for (string part = path;;)
            {
                if (names.TryGetValue(part, out var old) && old != part)
                    throw new InvalidDataException($"Windows에서 경로가 겹칩니다 · {path}");
                names[part] = part;
                int cut = part.LastIndexOf('/');
                if (cut < 0) break;
                part = part[..cut];
                if (files.ContainsKey(part)) throw new InvalidDataException("파일과 폴더가 겹칩니다.");
            }
            if (file == null ? !directories.Add(path) || files.ContainsKey(path) :
                directories.Contains(path) || !files.TryAdd(path, file))
                throw new InvalidDataException($"중복 경로입니다 · {path}");
            if (files.Count > TemplateManifest.MaxFiles + 1 || names.Count > 150000)
                throw new InvalidDataException("템플릿의 파일 수가 너무 많습니다.");
        }
        void Visit(string dir)
        {
            foreach (string path in Directory.EnumerateFileSystemEntries(dir))
            {
                ContentUnit.RejectLink(path);
                string relative = Path.GetRelativePath(source, path).Replace(Path.DirectorySeparatorChar, '/');
                if (Directory.Exists(path)) { Add(relative, null); Visit(path); }
                else Add(relative, new(new FileInfo(path).Length, () => File.OpenRead(path)));
            }
        }
        if (zip == null) Visit(source);
        else foreach (var entry in zip.Entries)
        {
            int kind = (entry.ExternalAttributes >> 16) & 0xf000;
            if (kind is not (0 or 0x4000 or 0x8000) || (entry.ExternalAttributes & (int)FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException("ZIP의 링크와 특수 파일은 지원하지 않습니다.");
            bool dir = entry.FullName.EndsWith('/');
            if (dir && entry.Length != 0 || !dir && kind == 0x4000) throw new InvalidDataException("ZIP 폴더를 확인하세요.");
            Add(dir ? entry.FullName[..^1] : entry.FullName, dir ? null : new(entry.Length, entry.Open));
        }
        return files;
    }

    private InstalledTemplate Inspect(string source, string? expected, bool verify, string? stage, CancellationToken token)
    {
        ContentUnit.RejectLink(source);
        using var zip = File.Exists(source) ? ZipFile.OpenRead(source) : null;
        var files = Inventory(source, zip, token);
        if (!files.Remove(TemplateManifest.FileName, out var descriptor) || descriptor.Size is <= 0 or > TemplateManifest.MaxManifest)
            throw new InvalidDataException("루트에 ked-template.json이 필요합니다.");
        var bytes = new byte[descriptor.Size];
        using (var input = descriptor.Open()) input.ReadExactly(bytes);
        string hash = Convert.ToHexStringLower(SHA256.HashData(bytes));
        if (expected != null && hash != expected) throw new InvalidDataException("공급한 패키지 지문과 다릅니다.");
        var m = TemplateManifest.Parse(bytes, launcher);
        if (m.Files.Length != files.Count) throw new InvalidDataException("파일 목록과 실제 구성이 다릅니다.");
        if (stage != null)
        {
            long space = AvailableSpace(stage);
            foreach (var f in files.Values)
                if (f.Size < 0 || (space -= f.Size) < 0) throw new IOException("설치 공간이 부족합니다.");
            File.WriteAllBytes(Path.Combine(stage, TemplateManifest.FileName), bytes);
        }
        // 전체 검사에서 지문이 달랐던 파일은 다음 목록에서도 확인한다.
        string? failed;
        lock (_gate) failed = _failedFiles.GetValueOrDefault(source);
        foreach (var f in m.Files)
        {
            token.ThrowIfCancellationRequested();
            if (!files.TryGetValue(f.Path, out var file) || file.Size == 0 &&
                (f.Path.EndsWith(".exe") || f.Path.EndsWith(".dll") || f.Path.EndsWith("/globalgamemanagers") || f.Path == "Player/Notices.txt"))
                throw new InvalidDataException($"필수 파일이 없거나 비었습니다 · {f.Path}");
            if (!verify && f.Path != failed && !f.Path.StartsWith("Editor/", StringComparison.Ordinal)) continue;
            using var input = file.Open();
            string? path = stage == null ? null : Path.Combine(stage, f.Path);
            if (path != null) Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using Stream output = path == null ? Stream.Null : File.Open(path, FileMode.CreateNew, FileAccess.Write);
            if (ContentPackage.Copy(input, output, file.Size, token) != f.Sha256)
            {
                if (stage == null)
                {
                    lock (_gate)
                    {
                        _failedFiles[source] = f.Path;
                        _display = null;
                    }
                }
                throw new InvalidDataException($"파일 지문이 다릅니다 · {f.Path}");
            }
        }
        if (failed != null && stage == null)
            lock (_gate) _failedFiles.Remove(source);
        if (m.EditVersion == 0) return new(m, hash);
        var spec = DialogueData.Descriptor(stage ?? source, verify);
        if ((spec.DateTop != null || spec.InitialRapport != null) && !m.Features.Contains("schedule"))
            throw new InvalidDataException("일정 기능이 없는 템플릿에 날짜 또는 회차 규칙이 포함되어 있습니다.");
        return new(m, hash) { Dialogue = spec };
    }

    internal Func<string, long> AvailableSpace { get; init; } = path => new DriveInfo(Path.GetPathRoot(path)!).AvailableFreeSpace;

    internal InstalledTemplate Read(string id, string version, string? expected, bool verify, bool refreshEditor = false)
    {
        string folder = Folder(id, version);
        if (!Directory.Exists(folder)) throw new InvalidDataException($"{id} {version}을 다시 설치하세요.");
        if (!verify && !refreshEditor && expected != null)
        {
            lock (_gate)
                if (_display is { } cached && cached.Folder == folder && cached.Game.Fingerprint == expected &&
                    Environment.TickCount64 - cached.At < 3000 && File.Exists(ContentUnit.Resolve(folder, cached.Game.Manifest.Executable)))
                    return cached.Game;
        }
        var result = Inspect(folder, expected, verify, null, default);
        if (result.Manifest.TemplateId != id || result.Manifest.Version != version)
            throw new InvalidDataException("설치 폴더와 게임이 다릅니다. 같은 판을 다시 설치하세요.");
        if (expected != null)
            lock (_gate) _display = (folder, Environment.TickCount64, result);
        return result;
    }

    private FileStream Acquire()
    {
        Directory.CreateDirectory(Root);
        string file = Path.Combine(Root, ".install.lock");
        ContentUnit.RejectLink(file);
        return File.Open(file, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
    }

    private static void Discard(string stage)
    {
        try { ContentUnit.RejectLink(stage); Directory.Delete(stage, true); }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException) { /* 다음 시작 때 재시도한다. */ }
    }

    internal void Recover()
    {
        try
        {
            if (!Directory.Exists(Root)) return;
            using var guard = Acquire();
            foreach (var family in Directory.EnumerateDirectories(Root))
            {
                var id = Path.GetFileName(family);
                if (!TemplateBinding.ValidId(id)) continue;
                ContentUnit.RejectLink(family);
                foreach (var old in Directory.EnumerateDirectories(family, Backup + "*"))
                {
                    string version = Path.GetFileName(old)[Backup.Length..];
                    if (!ToolVersion.TryParse(version, out _)) continue;
                    ContentUnit.RejectLink(old);
                    string destination = Folder(id, version);
                    if (Directory.Exists(destination)) Discard(old);
                    else Directory.Move(old, destination);
                }
            }
            foreach (string path in Directory.EnumerateDirectories(Root, Stage + "*"))
                if (Guid.TryParseExact(Path.GetFileName(path)[Stage.Length..], "N", out _)) Discard(path);
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException) { /* 다른 설치 작업을 건드리지 않는다. */ }
    }

    internal InstalledTemplate Install(string source, string? expected, CancellationToken token, string? expectedId = null,
        string? expectedVersion = null, Func<string, string, string?>? checkUsage = null)
    {
        token.ThrowIfCancellationRequested();
        source = Path.GetFullPath(source);
        for (DirectoryInfo? dir = new(source); dir != null; dir = dir.Parent)
            ContentUnit.RejectLink(dir.FullName);
        if (Root.StartsWith(Path.TrimEndingDirectorySeparator(source) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
            || Root.Equals(source, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("설치 위치 바깥의 패키지를 선택하세요.");
        using var guard = Acquire();
        string stage = Directory.CreateDirectory(Path.Combine(Root, Stage + Guid.NewGuid().ToString("N"))).FullName;
        try
        {
            var item = Inspect(source, expected, true, stage, token);
            var m = item.Manifest;
            if (expectedId != null && expectedId != m.TemplateId)
                throw new InvalidDataException($"{CatalogTemplate.Family(expectedId)} 템플릿을 선택하세요.");
            if (expectedVersion != null && expectedVersion != m.Version)
                throw new InvalidDataException("배포 버전과 템플릿 버전이 다릅니다.");
            foreach (string name in new[] { "sample-project", "Starter" })
            {
                string root = Path.Combine(stage, name);
                try { TemplateContent.CheckMaterial(root, item); }
                catch (Exception e) when (e is InvalidDataException or System.Text.Json.JsonException or
                    InvalidOperationException or FormatException or KeyNotFoundException or FileNotFoundException)
                {
                    throw new InvalidDataException($"{name} · {e.Message}", e);
                }
            }
            string folder = Folder(m.TemplateId, m.Version);
            token.ThrowIfCancellationRequested();
            if (Directory.Exists(folder))
            {
                // 이름이 같은 다른 판을 덮어쓰지 않는다. 복구에는 외부에서 확인한 지문이 필요하다.
                try { return Read(m.TemplateId, m.Version, item.Fingerprint, true); }
                catch (InvalidDataException) when (expected != null && checkUsage != null)
                {
                    var descriptor = ContentUnit.Resolve(folder, TemplateManifest.FileName);
                    if (File.Exists(descriptor) && CastingBatch.Fingerprint(descriptor) != expected)
                        throw new InvalidDataException("같은 버전의 다른 설치본입니다. 지문을 확인하고 먼저 제거하세요.");
                    if (checkUsage(m.TemplateId, m.Version) is { } problem) throw new InvalidDataException(problem);
                    token.ThrowIfCancellationRequested();
                    string backup = Path.Combine(Path.GetDirectoryName(folder)!, Backup + m.Version);
                    Directory.Move(folder, backup);
                    try { Directory.Move(stage, folder); }
                    catch
                    {
                        Directory.Move(backup, folder);
                        throw;
                    }
                    Forget(folder);
                    Discard(backup);
                    return item;
                }
            }
            Directory.CreateDirectory(Path.GetDirectoryName(folder)!);
            Directory.Move(stage, folder);
            Forget(folder);
            return item;
        }
        finally { if (Directory.Exists(stage)) Discard(stage); }
    }

    internal void Remove(string id, string version)
    {
        using var guard = Acquire();
        string folder = Folder(id, version);
        string stage = Path.Combine(Root, Stage + Guid.NewGuid().ToString("N"));
        Directory.Move(folder, stage);
        Forget(folder);
        Discard(stage);
    }

    private void Forget(string folder)
    {
        lock (_gate)
        {
            _display = null;
            _failedFiles.Remove(folder);
        }
    }
}
