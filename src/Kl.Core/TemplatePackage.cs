using System.Text.Json;

namespace Kl.Core;

public sealed record TemplateFile(string Path, string Sha256);

public sealed record TemplateManifest(string Format, string TemplateId, string Name, string Publisher, string Version,
    string Platform, string MinimumLauncher, string Launch, int ContentVersion, int SaveVersion,
    int EditVersion, string Executable, string[] Features, TemplateFile[] Files)
{
    internal const string FileName = "ked-template.json";
    public TemplateInfo? Catalog { get; init; }
    internal const int MaxFiles = 50000;
    internal const int MaxManifest = 16 * 1024 * 1024;
    internal static bool Label(string value) => value.Length is > 0 and <= 80 && value.Trim() == value && !value.Any(char.IsControl);
    internal static TemplateManifest Parse(byte[] bytes, ToolVersion launcher)
    {
        var m = JsonSerializer.Deserialize<TemplateManifest>(bytes, PlayerTemplate.Json);
        if (m is { EditVersion: not (0 or 1) })
            throw new InvalidDataException("이 버전에서는 대화 화면을 편집할 수 없습니다. 편집 세대를 확인하세요.");
        if (m is not { Format: "ked-template/2", Platform: "win-x64", Launch: "ked-launch/2",
                ContentVersion: 1, SaveVersion: 1, EditVersion: 0 or 1 } || !TemplateBinding.ValidId(m.TemplateId) ||
            !Label(m.Name) || !Label(m.Publisher) || !ToolVersion.TryParse(m.Version, out _) ||
            !ToolVersion.TryParse(m.MinimumLauncher, out var minimum))
            throw new InvalidDataException("템플릿 형식·게임·플랫폼 또는 호환 세대가 맞지 않습니다. 지원하는 패키지를 선택하세요.");
        if ((launcher == default ? LauncherSession.DevelopmentVersion : launcher) < minimum)
            throw new InvalidDataException($"Launcher {minimum} 이상이 필요합니다. 먼저 업데이트하세요.");
        m.Catalog?.Check(packaged: true);
        if (m.TemplateId is not (CatalogTemplate.Classic or CatalogTemplate.Cycle) && m.Catalog == null)
            throw new InvalidDataException("외부 템플릿은 catalog에 용도와 태그를 지정하세요.");
        var features = m.Features.ToHashSet(StringComparer.Ordinal);
        if (features.Count != m.Features.Length || !features.IsSupersetOf(["studioHome", "distributionHome"]) ||
            !features.IsSubsetOf(["studioHome", "distributionHome", "display", "schedule", "previewStart", "previewLine", "seek", "stand", "replaceText"]) ||
            features.Contains("seek") && !features.Contains("previewLine"))
            throw new InvalidDataException("지원 기능을 확인하세요. Cycle은 일정 홈에서 시작합니다.");

        if (m.Files.Length is 0 or > MaxFiles ||
            !System.Text.RegularExpressions.Regex.IsMatch(m.Executable, @"\APlayer/[A-Za-z0-9_-]+\.exe\z"))
            throw new InvalidDataException("템플릿 실행 파일과 목록을 확인하세요.");
        var screenshots = (m.Catalog?.Screenshots ?? []).Select(p => p.Path).ToHashSet(StringComparer.Ordinal);
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var f in m.Files)
        {
            if (f == null || !TemplateBinding.Digest(f.Sha256) || !paths.Add(f.Path))
                throw new InvalidDataException("템플릿 목록의 중복 이름 또는 지문을 확인하세요.");
            CheckPath(f.Path);
            if (f.Path.StartsWith("Editor/screenshots/", StringComparison.Ordinal) && screenshots.Remove(f.Path)) continue;
            if (m.EditVersion == 1 && f.Path is DialogueData.SpecFile or DialogueData.FrameFile or DialogueData.PlateFile)
                continue;
            if (f.Path.Split('/') is not ["Player" or "Starter" or "sample-project", _, ..])
                throw new InvalidDataException($"템플릿 구성에 없는 경로입니다 · {f.Path}");
        }
        if (screenshots.Count != 0) throw new InvalidDataException("스크린샷을 파일 목록에 추가하세요.");
        var exact = m.Files.Select(f => f.Path).ToHashSet(StringComparer.Ordinal);
        string data = "Player/" + Path.GetFileNameWithoutExtension(m.Executable) + "_Data/";
        void Require(string name)
        {
            if (!exact.Contains(name)) throw new InvalidDataException($"필수 파일을 목록에 추가하세요 · {name}");
        }
        Require(m.Executable);
        Require(data + "globalgamemanagers");
        Require("Player/UnityPlayer.dll");
        if (!exact.Contains("Player/GameAssembly.dll"))
        {
            Require("Player/MonoBleedingEdge/EmbedRuntime/mono-2.0-bdwgc.dll");
            Require(data + "Managed/Assembly-CSharp.dll");
        }
        Require("Player/Notices.txt");
        if (m.EditVersion == 1)
        {
            Require(DialogueData.SpecFile);
            Require(DialogueData.FrameFile);
            Require(DialogueData.PlateFile);
        }
        foreach (string prefix in new[] { "Starter/", "sample-project/" })
        {
            if (exact.Contains(prefix + KedProject.FileName))
                throw new InvalidDataException("시작 자료나 견본에 작품 명세를 포함할 수 없습니다.");
            Require(prefix + "story/project.vnproject.json");
            Require(prefix + "game/script/index.json");
            if (features.Contains("schedule")) Require(prefix + TemplateContent.Schedule);
        }
        return m;
    }

    internal static void CheckPath(string path)
    {
        ContentUnit.CheckPath(path);
        string[] parts = path.ToLowerInvariant().Split('/');
        if (parts[0] is "starter" or "sample-project" &&
            (parts is [_, "stories" or "saves" or "saves-project", ..] or [_, "game", "story", ..] ||
             parts[^1] is "ked-project.json" or "ked-template.json" or "compose.json" ||
             parts[^1].EndsWith(".vnproject.json") && path is not ("Starter/story/project.vnproject.json" or "sample-project/story/project.vnproject.json")))
            throw new InvalidDataException($"작품 명세·구형 자료·추가 원고를 제거하세요 · {path}");
        if (parts[0] == "player" && (parts.Any(part => part is "story" or "starter" or "sample-project" or "player-links" or
            "saves" or "saves-project" or "stories" or "art-src" or "logs" or "ked-project.json" or "ked-template.json" or
            "ked-template.required" or "player.txt" or "save.json") ||
            Path.GetExtension(parts[^1]) is ".log" or ".pdb" or ".tmp" or ".lock" or ".vnproject" ||
            parts[^1].EndsWith(".vnproject.json") || parts[^1].EndsWith(".vnstory.json")))
            throw new InvalidDataException($"게임 배포 폴더에서 제작·저장 파일을 빼세요 · {path}");
        if (path.Count(c => c == '/') > 48 || Path.GetFileName(path).ToLowerInvariant() is
            "ked-template.required" or "player.lock" or "player-request.json" or "player-trace.json" or "ked-player.json" or "runtime.target.json")
            throw new InvalidDataException($"템플릿에 포함할 수 없는 파일입니다 · {path}");
    }
}

public sealed record InstalledTemplate(TemplateManifest Manifest, string Fingerprint)
{
    internal DialogueSpec? Dialogue { get; init; }
    public string Label => $"{Manifest.Name} {Manifest.Version}";

    internal void Check(ProjectView project, TemplateBinding b)
    {
        var m = Manifest;
        if (b.TemplateId != m.TemplateId || b.Version != m.Version || b.Fingerprint != Fingerprint ||
            b.ContentVersion != m.ContentVersion || b.SaveVersion != m.SaveVersion)
            throw new InvalidDataException("작품과 설치된 템플릿의 버전 또는 지문이 다릅니다.");
    }
}

internal static class TemplateContent
{
    internal const string Schedule = "game/cycle/schedule.json";

    internal static void CheckMaterial(string root, InstalledTemplate package)
    {
        using var input = File.OpenRead(ContentUnit.Resolve(root, "story/project.vnproject.json"));
        var options = new JsonDocumentOptions { AllowDuplicateProperties = false };
        using var doc = JsonDocument.Parse(input, options);
        var manuscript = doc.RootElement;
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (manuscript.GetProperty("formatVersion").GetInt32() != 5)
            throw new InvalidDataException("지원하지 않는 원고 형식입니다.");
        foreach (var entry in manuscript.GetProperty("files").EnumerateArray())
        {
            var id = entry.GetProperty("id").GetString();
            string path = entry.GetProperty("path").GetString() ?? "";
            if (string.IsNullOrWhiteSpace(id) || id.Contains('/') || path != $"chapters/{id}.vnstory.json" ||
                !paths.Add("story/" + path))
                throw new InvalidDataException($"원고 챕터 경로 또는 중복 ID를 확인하세요 · {path}");
            using var chapter = File.OpenRead(ContentUnit.Resolve(root, "story/" + path));
            using var data = JsonDocument.Parse(chapter, options);
            if (data.RootElement.GetProperty("fileId").GetString() != id ||
                data.RootElement.GetProperty("formatVersion").GetInt32() != 3)
                throw new InvalidDataException($"원고 챕터의 ID와 형식을 확인하세요 · {path}");
        }
        if (paths.Count == 0 || !paths.SetEquals(DistributionStory.Walk(root, "story")
            .Where(name => name.EndsWith(".vnstory.json", StringComparison.OrdinalIgnoreCase))))
            throw new InvalidDataException("원고 목록과 챕터 파일이 다릅니다.");
        var playback = new DistributionStory(root, KedProject.StoryFolderName);
        playback.InspectIndexed();
        Extra(root, package, playback);
    }

    internal static string? Extra(string root, InstalledTemplate package, DistributionStory data)
    {
        var manifest = package.Manifest;
        // Classic은 선택 자료가 없거나 손상되면 기본 화면으로 실행한다. 배포할 때만 참조를 강제한다.
        if (data.ForDistribution && manifest.TemplateId == "ked-template-classic")
            ClassicDistribution.Collect(root, data);
        if (manifest.Features.Contains("schedule"))
        {
            var chapters = new HashSet<string>(StringComparer.Ordinal);
            foreach (string file in data.Files.Where(f => f.EndsWith(KedProject.ProgressionSuffix, StringComparison.OrdinalIgnoreCase)))
            {
                using var input = File.OpenRead(ContentUnit.Resolve(root, file));
                using var doc = JsonDocument.Parse(input);
                if (doc.RootElement.ValueKind != JsonValueKind.Object || !doc.RootElement.TryGetProperty("ChapterId", out var key) ||
                    key.ValueKind != JsonValueKind.String || key.GetString() is not { Length: > 0 } chapter)
                    throw new InvalidDataException($"{file} · Cycle의 ChapterId가 없습니다.");
                if (!chapters.Add(chapter)) throw new InvalidDataException($"{file} · ChapterId가 중복됩니다 · {chapter}");
            }
            using var schedule = File.OpenRead(ContentUnit.Resolve(root, Schedule));
            using var records = JsonDocument.Parse(schedule);
            var ids = new HashSet<string>(StringComparer.Ordinal);
            if (records.RootElement.ValueKind != JsonValueKind.Array)
                throw new InvalidDataException($"{Schedule} · 일정 목록이 필요합니다.");
            foreach (var row in records.RootElement.EnumerateArray())
            {
                if (row.ValueKind != JsonValueKind.Object || !row.TryGetProperty("Id", out var key) ||
                    key.ValueKind != JsonValueKind.String || key.GetString() is not { Length: > 0 } id)
                    throw new InvalidDataException($"{Schedule} · {ids.Count + 1}번째 일정의 ID가 없습니다.");
                if (!ids.Add(id)) throw new InvalidDataException($"{Schedule} · 일정 ID가 중복됩니다 · {id}");
                if (!row.TryGetProperty("ChapterId", out var target) || target.ValueKind != JsonValueKind.String ||
                    target.GetString() is not { Length: > 0 } chapter)
                    throw new InvalidDataException($"{Schedule} · 일정 {id}에 ChapterId가 없습니다.");
                if (!chapters.Contains(chapter))
                    throw new InvalidDataException($"{Schedule} · 일정 {id}의 ChapterId({chapter})를 game/script에서 찾을 수 없습니다.");
            }
            if (ids.Count == 0) throw new InvalidDataException($"{Schedule} · 일정이 비었습니다.");
            data.Files.Add(Schedule);
        }
        string? digest = null;
        if (package.Dialogue is { } spec)
        {
            var state = DialogueData.Read(root, spec);
            if (state.Warning != null) throw new InvalidDataException(state.Warning);
            digest = state.Revision;
            if (state.Hash != null) data.Files.Add(DialogueData.FileName);
            if (state.Values.Image != null) data.Files.Add(DialogueData.ImagePath(state.Values.Image.Hash));
        }
        foreach (string folder in new[] { "game/ui", "game/theme" })
        foreach (string file in DistributionStory.Walk(root, folder))
        {
            if (package.Dialogue != null && folder == "game/ui" && file == DialogueData.FileName) continue;
            if (!file.StartsWith(folder + "/images/", StringComparison.Ordinal) || !file.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"지원하지 않는 화면 수정 자료입니다 · {file}");
            // 편집 이력에서만 참조하는 그림은 작품에 남긴다.
            if (package.Dialogue != null && folder == "game/ui") continue;
            CastingMedia.Check(root, new(CastingKind.Background, file, file));
            data.Files.Add(file);
        }
        return digest;
    }
}
