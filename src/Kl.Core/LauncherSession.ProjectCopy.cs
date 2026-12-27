using System.Security.Cryptography;
using System.Text.Json;

namespace Kl.Core;

public sealed partial class LauncherSession
{
    // 동봉 템플릿을 추가하기 전에 이름과 경로를 확인한다. 실제 복사 직전에도 다시 검사한다.
    public string? CheckProjectDestination(string parent, string name)
    {
        try { ProjectDestination(parent, name); return null; }
        catch (Exception e) when (CastingError(e)) { return e.Message; }
    }

    private (string Parent, string Destination) ProjectDestination(string parent, string name, bool sample = false)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Contains('/') || name.Length > 80)
            throw new InvalidDataException("작품 이름을 80자 이내로 입력하세요.");
        ContentUnit.CheckPath(name);
        if (!Path.IsPathFullyQualified(parent) || !Directory.Exists(parent))
            throw new InvalidDataException("저장할 상위 폴더를 선택하세요.");
        parent = Path.GetFullPath(parent);
        for (var dir = new DirectoryInfo(parent); dir != null; dir = dir.Parent)
        {
            ContentUnit.RejectLink(dir.FullName);
            if (dir.FullName.Equals(_paths.ToolsDirectory, StringComparison.OrdinalIgnoreCase) ||
                dir.FullName.Equals(UserRoot, StringComparison.OrdinalIgnoreCase) ||
                dir.FullName.Equals(_templates.Root, StringComparison.OrdinalIgnoreCase) ||
                !sample && dir.FullName.Equals(_paths.SamplesDirectory, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("설치 도구와 견본 밖에 저장하세요.");
        }
        if (KedProject.Find(parent) != null) throw new InvalidDataException("기존 작품 밖에 저장하세요.");
        string destination = ContentUnit.Resolve(parent, name);
        if (Path.Exists(destination)) throw new InvalidDataException("같은 이름의 파일이나 폴더가 있습니다. 다른 이름을 입력하세요.");
        return (parent, destination);
    }

    // 작품 사본은 새 폴더에서 완성한 뒤 공개한다. 작업 중인 작품과 최근 목록은 열기 전까지 건드리지 않는다.
    public ProjectRead SaveProjectCopy(ProjectView source, string parent, string name) =>
        CopyProject(source, parent, name, null, false);

    private ProjectRead CopyProject(ProjectView source, string parent, string name, InstalledTemplate? package, bool sample, UserRelease? release = null)
    {
        string? stage = null;
        try
        {
            RequireStableProject(source.Folder);
            (parent, string destination) = ProjectDestination(parent, name, sample);

            if (package == null && KedProject.Read(source.Folder).Project?.Manifest != source.Manifest)
                throw new InvalidDataException("원본을 다시 여세요.");
            var before = CopyInventory(source.Folder);
            stage = Directory.CreateDirectory(Path.Combine(parent, $".ked-copy-{Guid.NewGuid():N}")).FullName;
            foreach (var (relative, hash) in before)
            {
                string file = Path.Combine(stage, relative);
                if (hash == null) Directory.CreateDirectory(file);
                else File.Copy(Path.Combine(source.Folder, relative), file);
            }
            if (!before.SequenceEqual(CopyInventory(stage)) || !before.SequenceEqual(CopyInventory(source.Folder)))
                throw new IOException("복사 중 원본이 바뀌었습니다. 변경 내용을 확인하고 다시 저장하세요.");

            if (package == null && KedProject.Read(stage).Project?.Manifest != source.Manifest)
                throw new InvalidDataException("복사 중 작품 명세가 바뀌었습니다.");
            if (package == null) StorySync.CheckCurrent(stage);
            var manifest = ProjectManifest.New(name, source.Template);
            File.WriteAllBytes(Path.Combine(stage, KedProject.FileName), manifest.Bytes());
            var copy = KedProject.Read(stage).Project ?? throw new InvalidDataException("사본의 프로젝트 파일을 읽을 수 없습니다.");
            if (copy.Story is { } story)
            {
                CheckCopyPaths(stage, story.Folder);
                if (package != null)
                {
                    StorySync.CheckCurrent(stage);
                    SeedTemplateOutputs(stage, Path.GetFileName(source.Folder), package.Manifest);
                    StorySync.CheckCurrent(stage);
                }
                StorySync.RenameCopy(stage);
            }
            if (package != null)
            {
                package.Check(copy, manifest.Binding);
                if (release != null)
                {
                    using var batch = new CastingBatch(stage);
                    StageLayout(stage, package, release, batch);
                    batch.Commit();
                }
                if (package.Dialogue is { } spec) DialogueData.Read(stage, spec);
                _templates.Read(copy.Template.Id, copy.Template.Version, copy.Template.Fingerprint, true);
            }
            else if (File.Exists(Path.Combine(stage, DialogueData.FileName)) &&
                SelectedPlayer(source).Package?.Dialogue is { } installedSpec)
            {
                DialogueData.Read(stage, installedSpec);
            }
            if (KedProject.Read(stage).Project?.Manifest != manifest) throw new InvalidDataException("사본의 명세가 변경되었습니다.");
            RequireStableProject(source.Folder);
            if (!before.SequenceEqual(CopyInventory(source.Folder)))
                throw new IOException("복사 중 원본이 바뀌었습니다. 변경 내용을 확인하고 다시 저장하세요.");
            Directory.Move(stage, destination);
            stage = null;
            var result = KedProject.Read(destination);
            try { ReadSources(destination, out _); }
            catch (Exception e) when (ContentError(e)) { return result with { SourceProblem = e.Message }; }
            return result;
        }
        catch (Exception e) when (ContentError(e) || e is InvalidOperationException)
        {
            return new(null, $"사본 저장 실패 · {e.Message}");
        }
        finally
        {
            if (stage != null)
            {
                try { Directory.Delete(stage, recursive: true); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { /* 공개하지 않은 임시 사본만 남긴다. */ }
            }
        }
    }

    // 독립 도구로 사본을 열어도 원본이나 외부 폴더에 쓰지 않도록 내보내기와 합성 경로를 확인한다.
    private static void CheckCopyPaths(string root, string story)
    {
        if (File.Exists(Path.Combine(story, "staging", "compose.json")))
            throw new InvalidDataException("작품 밖으로 연결될 수 있는 합성 설정을 제거하세요.");
        string history = Path.Combine(story, "exported", ".delivered.json");
        if (!File.Exists(history)) return;
        using var record = JsonDocument.Parse(File.ReadAllBytes(history));
        if (record.RootElement.TryGetProperty("files", out var entries))
            foreach (var entry in entries.EnumerateArray())
                if (entry.GetProperty("folder").GetString() != "../../game/script")
                    throw new InvalidDataException("작품 밖으로 연결될 수 있는 원고 출력 경로를 확인하세요.");
    }

    // 설치 패키지에서 새로 만든 비공개 사본에만 최초 출력 소유권을 부여한다.
    private static void SeedTemplateOutputs(string root, string prefix, TemplateManifest manifest)
    {
        string exported = Path.Combine(root, "story", "exported");
        string staging = Path.Combine(root, "story", "staging");
        string delivered = Path.Combine(exported, ".delivered.json");
        string composed = Path.Combine(staging, ".composed.json");
        if (File.Exists(delivered) || File.Exists(composed)) return;

        var script = Path.Combine(root, "game", "script");
        if (!Directory.Exists(script)) return;
        bool staged = KedProject.HasActiveYarn(staging);
        var expected = manifest.Files.ToDictionary(f => f.Path, f => f.Sha256, StringComparer.Ordinal);
        var director = new List<object>();
        var tools = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (string path in Directory.EnumerateFiles(script).Order(StringComparer.Ordinal))
        {
            string name = Path.GetFileName(path);
            string? format = name == "index.json" ? "ScriptIndex" :
                name.EndsWith(".progression.json", StringComparison.Ordinal) ? "Progression" :
                name.EndsWith(".yarn", StringComparison.Ordinal) ? "DialogueYarn" : null;
            if (format == null) continue;
            string key = $"{prefix}/game/script/{name}";
            using var stream = File.OpenRead(path);
            string sha256 = Convert.ToHexStringLower(SHA256.HashData(stream));
            if (!expected.TryGetValue(key, out var hash) || !sha256.Equals(hash, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"템플릿의 재생 파일을 확인하세요 · {key}");
            if (staged && format == "DialogueYarn") tools.Add(name, sha256);
            else director.Add(new { format, folder = "../../game/script", name, sha256 });
        }
        if (director.Count == 0 && tools.Count == 0) return;
        Directory.CreateDirectory(exported);
        using (var file = File.Open(delivered, FileMode.CreateNew, FileAccess.Write))
            JsonSerializer.Serialize(file, new { files = director });
        if (tools.Count != 0)
        {
            using var file = File.Open(composed, FileMode.CreateNew, FileAccess.Write);
            JsonSerializer.Serialize(file, new { files = tools });
        }
    }

    private static SortedDictionary<string, string?> CopyInventory(string root)
    {
        var files = new SortedDictionary<string, string?>(StringComparer.Ordinal);
        Visit(root);
        return files;

        void Visit(string folder)
        {
            ContentUnit.RejectLink(folder);
            foreach (var path in Directory.EnumerateFileSystemEntries(folder))
            {
                string name = Path.GetFileName(path);
                if (folder == root && name is not (LayoutPin or KedProject.FileName or "ked-sources.json" or
                    "story" or "game" or "assets" or "motions" or "art-src" or ".gitignore" or
                    ".gitattributes" or "README.md" or "LICENSE" or "LICENSE.txt")) continue;
                if (name == ".ked" || name.StartsWith(".ked-", StringComparison.OrdinalIgnoreCase) && name != ".ked-sync.json" ||
                    name.ToLowerInvariant() is ".git" or ".vs" or "player-request.json" or "player-trace.json"
                        or "player.lock" or "player.log" or "runtime.target.json" ||
                    Path.GetExtension(name).ToLowerInvariant() is ".tmp" or ".log" or ".lock" or ".bak" or ".part")
                    continue;
                ContentUnit.RejectLink(path);
                string relative = Path.GetRelativePath(root, path);
                if (Directory.Exists(path))
                {
                    files.Add(relative, null);
                    Visit(path);
                }
                else
                {
                    using var stream = File.OpenRead(path);
                    files.Add(relative, Convert.ToHexString(SHA256.HashData(stream)));
                }
            }
        }
    }
}
