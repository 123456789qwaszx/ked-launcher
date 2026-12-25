using System.Security.Cryptography;
using System.Text.Json;

namespace Kl.Core;

public sealed partial class LauncherSession
{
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
            if (package == null) StorySync.CheckCurrent(stage, KedProject.StoryFolderName);
            var manifest = ProjectManifest.New(name, source.Template);
            File.WriteAllBytes(Path.Combine(stage, KedProject.FileName), manifest.Bytes());
            var copy = KedProject.Read(stage).Project ?? throw new InvalidDataException("사본의 프로젝트 파일을 읽을 수 없습니다.");
            if (copy.Story is { } story)
            {
                CheckCopyPaths(stage, story.Folder);
                if (package != null) StorySync.CheckCurrent(stage, story.Name);
                StorySync.RenameCopy(stage, story.Name);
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
            if (KedProject.Read(stage).Project?.Manifest != manifest) throw new InvalidDataException("사본의 명세가 변경되었습니다.");
            RequireStableProject(source.Folder);
            Directory.Move(stage, destination);
            stage = null;
            return KedProject.Read(destination);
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
