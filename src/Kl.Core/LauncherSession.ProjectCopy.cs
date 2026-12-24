using System.Security.Cryptography;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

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
            if (Remote is { Saving: true } remote && remote.Root == source.Folder)
                throw new InvalidDataException("저장·합성을 마친 뒤 사본을 만드세요.");
            (parent, string destination) = ProjectDestination(parent, name, sample);

            if (KedProject.Read(source.Folder).Project == null) throw new InvalidDataException("원본을 다시 여세요.");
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

            var copy = KedProject.Read(stage).Project ?? throw new InvalidDataException("사본의 프로젝트 파일을 읽을 수 없습니다.");
            string selectionPath = Path.Combine(stage, SelectionFile);
            bool required = CheckTemplateMarker(stage);
            TemplateBinding? binding = package?.Bind();
            if (File.Exists(selectionPath))
            {
                if (new FileInfo(selectionPath).Length > PlayerTemplate.Limit)
                    throw new InvalidDataException("선택 파일이 너무 큽니다.");
                byte[] bytes = File.ReadAllBytes(selectionPath);
                if (IsBound(bytes)) binding = TemplateBinding.Read(bytes).NewCopy();
            }
            if (binding != null)
            {
                var installed = _templates.Read(binding.TemplateId, binding.Version, binding.Fingerprint, true);
                installed.Check(copy, binding);
                if (release != null)
                {
                    using var batch = new CastingBatch(stage);
                    StageLayout(stage, installed, release, batch);
                    batch.Commit();
                }
                if (installed.Dialogue is { } spec) DialogueData.Read(stage, spec);
                File.WriteAllBytes(selectionPath, JsonSerializer.SerializeToUtf8Bytes(binding, PlayerTemplate.Json));
                File.WriteAllText(Path.Combine(stage, RequiredSelection), TemplateBinding.Protocol);
            }
            else if (required)
                throw new InvalidDataException("작품의 템플릿 선택 파일을 복구하세요.");
            else if (File.Exists(selectionPath))
            {
                // 외부 실행 경로는 프로그램의 로컬 연결에만 둔다. 선택 파일은 정해진 명세만 받는다.
                using var input = File.OpenRead(Path.Combine(stage, SelectionFile));
                if (input.Length > PlayerTemplate.Limit ||
                    JsonSerializer.Deserialize<Selection>(input, PlayerTemplate.Json) is not { Format: "ked-player-selection/1" } selection)
                    throw new InvalidDataException("작품의 Player 선택 파일을 확인하세요.");
                selection.Template?.Validate();
            }
            foreach (var story in copy.Stories)
            {
                CheckCopyPaths(stage, story.Folder);
                StorySync.CheckCurrent(stage, story.Name);
            }
            string manifest = Path.Combine(stage, KedProject.FileName);
            var data = JsonNode.Parse(File.ReadAllText(manifest))!.AsObject();
            data["name"] = name;
            File.WriteAllText(manifest, data.ToJsonString(new JsonSerializerOptions
                { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }).ReplaceLineEndings("\n") + "\n");
            foreach (var story in copy.Stories) StorySync.RenameCopy(stage, story.Name);
            if (KedProject.Read(stage).Project?.Name != name) throw new InvalidDataException("새 작품 이름을 확인할 수 없습니다.");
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
        void Check(string folder, string? path)
        {
            if (string.IsNullOrWhiteSpace(path)) return;
            string normalized = path.Replace('\\', '/');
            if (normalized.Contains(':') || normalized.StartsWith('/') ||
                !Path.GetFullPath(normalized, folder).StartsWith(root + Path.DirectorySeparatorChar, StringComparison.Ordinal))
                throw new InvalidDataException("작품 밖으로 연결된 내보내기 또는 합성 경로를 독립 도구에서 확인하세요.");
        }

        string staging = Path.Combine(story, "staging");
        string settings = Path.Combine(staging, "compose.json");
        if (File.Exists(settings))
        {
            using var data = JsonDocument.Parse(File.ReadAllBytes(settings));
            foreach (var item in data.RootElement.EnumerateObject())
                switch (item.Name.ToLowerInvariant())
                {
                    case "dialogue" or "out": Check(staging, item.Value.GetString()); break;
                    case "motions" when item.Value.ValueKind == JsonValueKind.Array:
                        foreach (var motion in item.Value.EnumerateArray()) Check(staging, motion.GetString());
                        break;
                }
        }
        string history = Path.Combine(story, "exported", ".delivered.json");
        if (!File.Exists(history)) return;
        using var record = JsonDocument.Parse(File.ReadAllBytes(history));
        if (record.RootElement.TryGetProperty("files", out var entries))
            foreach (var entry in entries.EnumerateArray())
                if (entry.TryGetProperty("folder", out var path)) Check(story, path.GetString());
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
                if (folder == root && name is not (LayoutPin or KedProject.FileName or SelectionFile or RequiredSelection or "ked-sources.json" or
                    "stories" or "game" or "assets" or "motions" or "players" or "art-src" or ".gitignore" or
                    ".gitattributes" or "README.md" or "LICENSE" or "LICENSE.txt")) continue;
                if (name.StartsWith(".ked-", StringComparison.OrdinalIgnoreCase) && name != ".ked-sync.json" ||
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
