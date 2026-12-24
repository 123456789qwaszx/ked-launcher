using System.Text.Json;

namespace Kl.Core;

public sealed record TemplateFile(string Path, string Sha256);

public sealed record TemplateManifest(string Format, string TemplateId, string Name, string Publisher, string Version,
    string Platform, string MinimumLauncher, string Launch, string ProjectVersion, int ContentVersion, int SaveVersion,
    int EditVersion, string Story, string Executable, string[] Features, TemplateFile[] Files)
{
    internal const string FileName = "ked-template.json";
    public TemplateInfo? Catalog { get; init; }
    internal const int MaxFiles = 50000;
    internal const int MaxManifest = 16 * 1024 * 1024;
    internal static bool Label(string value) => value.Length is > 0 and <= 80 && value.Trim() == value && !value.Any(char.IsControl);
    internal static void StoryName(string name)
    {
        ContentUnit.CheckPath(name);
        if (name.Contains('/')) throw new InvalidDataException("이야기 폴더 이름을 확인하세요.");
    }

    internal static TemplateManifest Parse(byte[] bytes, ToolVersion launcher)
    {
        var m = JsonSerializer.Deserialize<TemplateManifest>(bytes, PlayerTemplate.Json);
        if (m is { EditVersion: not (0 or 1) })
            throw new InvalidDataException("이 버전에서는 대화 화면을 편집할 수 없습니다. 편집 세대를 확인하세요.");
        if (m is not { Format: "ked-template/1", Platform: "win-x64", Launch: "ked-launch/1",
                ContentVersion: 1, SaveVersion: 1, EditVersion: 0 or 1 } || !TemplateBinding.ValidId(m.TemplateId) ||
            !Label(m.Name) || !Label(m.Publisher) || !ToolVersion.TryParse(m.Version, out _) ||
            !ToolVersion.TryParse(m.MinimumLauncher, out var minimum) || !ToolVersion.TryParse(m.ProjectVersion + ".0", out _))
            throw new InvalidDataException("템플릿 형식·게임·플랫폼 또는 호환 세대가 맞지 않습니다. 지원하는 패키지를 선택하세요.");
        if ((launcher == default ? LauncherSession.DevelopmentVersion : launcher) < minimum)
            throw new InvalidDataException($"Launcher {minimum} 이상이 필요합니다. 먼저 업데이트하세요.");
        m.Catalog?.Check();
        if (m.TemplateId is not (CatalogTemplate.Classic or CatalogTemplate.Cycle) && m.Catalog == null)
            throw new InvalidDataException("외부 템플릿은 catalog에 용도와 태그를 지정하세요.");
        StoryName(m.Story);
        var features = m.Features.ToHashSet(StringComparer.Ordinal);
        if (features.Count != m.Features.Length || !features.IsSupersetOf(["studioHome", "distributionHome", "display"]) ||
            !features.IsSubsetOf(["studioHome", "distributionHome", "display", "schedule", "story", "line", "previewLine", "seek", "stand", "replaceText"]) ||
            features.Contains("schedule") != (m.TemplateId == TemplateBinding.Cycle) || features.Contains("seek") && !features.Contains("previewLine") ||
            m.TemplateId == TemplateBinding.Cycle && (features.Contains("story") || features.Contains("line")))
            throw new InvalidDataException("지원 기능을 확인하세요. Cycle은 일정 홈에서 시작합니다.");

        if (m.Files.Length is 0 or > MaxFiles || m.Executable.Split('/') is not ["Player", var exe] ||
            !exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("템플릿 실행 파일과 목록을 확인하세요.");
        var screenshots = (m.Catalog?.Screenshots ?? []).Select(p => p.Path).ToHashSet(StringComparer.Ordinal);
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var f in m.Files)
        {
            if (f == null || !TemplateBinding.Digest(f.Sha256) || !paths.Add(f.Path))
                throw new InvalidDataException("템플릿 목록의 중복 이름 또는 지문을 확인하세요.");
            CheckPath(f.Path);
            if (screenshots.Remove(f.Path)) continue;
            if (m.EditVersion == 1 && f.Path is DialogueData.SpecFile or DialogueData.FrameFile or DialogueData.PlateFile)
                continue;
            if (f.Path is not ("Notices.txt" or "Cover.png") &&
                f.Path.Split('/') is not ["Player" or "Starter" or "sample-project", _, ..])
                throw new InvalidDataException($"템플릿 구성에 없는 경로입니다 · {f.Path}");
        }
        if (screenshots.Count != 0) throw new InvalidDataException("스크린샷을 파일 목록에 추가하세요.");
        var exact = m.Files.Select(f => f.Path).ToHashSet(StringComparer.Ordinal);
        string data = "Player/" + Path.GetFileNameWithoutExtension(exe) + "_Data/";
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
        Require("Notices.txt");
        if (m.EditVersion == 1)
        {
            Require(DialogueData.SpecFile);
            Require(DialogueData.FrameFile);
            Require(DialogueData.PlateFile);
        }
        foreach (string prefix in new[] { "Starter/", "sample-project/" })
        {
            Require(prefix + KedProject.FileName);
            if (m.TemplateId == TemplateBinding.Cycle) Require(prefix + TemplateContent.Schedule);
        }
        return m;
    }

    // 기존 도구가 생성하는 두 숨김 기록만 허용한다.
    internal static void CheckPath(string path)
    {
        if (path.Split('/') is ["Starter" or "sample-project", "stories", _, "staging", ".composed.json"] or
            ["Starter" or "sample-project", "stories", _, "exported", ".delivered.json"])
            path = path[..path.LastIndexOf('/')] + "/record.json";
        ContentUnit.CheckPath(path);
        string[] parts = path.ToLowerInvariant().Split('/');
        if (parts[0] == "player" && (parts.Any(part => part is "starter" or "sample-project" or "player-links" or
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
    internal TemplateBinding Bind() => new TemplateBinding(TemplateBinding.Protocol, "", "", Manifest.TemplateId,
        Manifest.Version, Fingerprint, Manifest.ContentVersion, Manifest.SaveVersion, Manifest.Story).NewCopy();

    internal void Check(ProjectView project, TemplateBinding b)
    {
        var m = Manifest;
        ToolVersion.TryParse(m.ProjectVersion + ".0", out var api);
        if (b.TemplateId != m.TemplateId || b.Version != m.Version || b.Fingerprint != Fingerprint ||
            b.ContentVersion != m.ContentVersion || b.SaveVersion != m.SaveVersion || b.Story != m.Story ||
            project.Player == null || !PlayerMatch.Of(project.Player, api).Ok ||
            !project.Stories.Any(s => s.Name == b.Story && s.HasGame))
            throw new InvalidDataException("선택한 게임과 작품의 지문·호환 버전·대상 이야기가 맞지 않습니다.");
    }
}

internal static class TemplateContent
{
    internal const string Schedule = "game/cycle/schedule.json";

    internal static string? Extra(string root, InstalledTemplate package, DistributionStory data)
    {
        var manifest = package.Manifest;
        // Classic은 선택 자료가 없거나 손상되면 기본 화면으로 실행한다. 배포할 때만 참조를 강제한다.
        if (data.ForDistribution && manifest.TemplateId == "ked-template-classic")
            ClassicDistribution.Collect(root, data);
        if (manifest.TemplateId == TemplateBinding.Cycle)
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
                    throw new InvalidDataException($"{Schedule} · 일정 {id}의 ChapterId({chapter})를 game/story/{manifest.Story}에서 찾을 수 없습니다.");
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
