using System.Security.Cryptography;
using System.Text.Json;

namespace Kl.Core;

public sealed record TemplateFile(string Path, string Sha256);

public sealed record TemplateManifest(string Format, string TemplateId, string Name, string Publisher, string Version,
    string Platform, string MinimumLauncher, string Launch, string ProjectVersion, int ContentVersion, int SaveVersion,
    int EditVersion, string Story, string Executable, string[] Features, TemplateFile[] Files)
{
    internal const string FileName = "ked-template.json";
    internal const int MaxFiles = 50000;
    internal const int MaxManifest = 16 * 1024 * 1024;
    internal const string Cycle = "ked-template-cycle";
    internal static bool ValidId(string id) => id is "ked-template-classic" or Cycle;
    internal static bool Digest(string hash) => hash.Length == 64 && hash.All(char.IsAsciiHexDigitLower);
    internal static bool Label(string value) => value.Length is > 0 and <= 80 && value.Trim() == value && !value.Any(char.IsControl);
    internal static void StoryName(string name)
    {
        ContentUnit.CheckPath(name);
        if (name.Contains('/')) throw new InvalidDataException("이야기 폴더 이름을 확인하세요.");
    }

    internal static TemplateManifest Parse(byte[] bytes, ToolVersion launcher)
    {
        var m = JsonSerializer.Deserialize<TemplateManifest>(bytes, PlayerTemplate.Json);
        if (m is not { Format: "ked-template/1", Platform: "win-x64", Launch: "ked-launch/1",
                ContentVersion: 1, SaveVersion: 1, EditVersion: 0 } || !ValidId(m.TemplateId) ||
            !Label(m.Name) || !Label(m.Publisher) || !ToolVersion.TryParse(m.Version, out _) ||
            !ToolVersion.TryParse(m.MinimumLauncher, out var minimum) || !ToolVersion.TryParse(m.ProjectVersion + ".0", out _))
            throw new InvalidDataException("템플릿 형식·게임·플랫폼 또는 호환 세대가 맞지 않습니다. 지원하는 패키지를 선택하세요.");
        if ((launcher == default ? new ToolVersion(0, 8, 2) : launcher) < minimum)
            throw new InvalidDataException($"Launcher {minimum} 이상이 필요합니다. 먼저 업데이트하세요.");
        StoryName(m.Story);
        var features = m.Features.ToHashSet(StringComparer.Ordinal);
        if (features.Count != m.Features.Length || !features.IsSupersetOf(["studioHome","distributionHome","display"]) ||
            !features.IsSubsetOf(["studioHome","distributionHome","display","schedule","story","line","previewLine","seek","stand","replaceText"]) ||
            features.Contains("schedule") != (m.TemplateId == Cycle) || features.Contains("seek") && !features.Contains("previewLine") ||
            m.TemplateId == Cycle && (features.Contains("story") || features.Contains("line")))
            throw new InvalidDataException("지원 기능을 확인하세요. Cycle은 일정 홈에서 시작합니다.");

        if (m.Files.Length is 0 or > MaxFiles || m.Executable.Split('/') is not ["Player", var exe] ||
            !exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("템플릿 실행 파일과 목록을 확인하세요.");
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var f in m.Files)
        {
            if (f == null || !Digest(f.Sha256) || !paths.Add(f.Path))
                throw new InvalidDataException("템플릿 목록의 중복 이름 또는 지문을 확인하세요.");
            CheckPath(f.Path);
            if (f.Path is not ("Notices.txt" or "Cover.png") &&
                f.Path.Split('/') is not ["Player" or "Starter" or "sample-project", _, ..])
                throw new InvalidDataException($"템플릿 구성에 없는 경로입니다 · {f.Path}");
        }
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
        foreach (string prefix in new[] { "Starter/", "sample-project/" })
        {
            Require(prefix + KedProject.FileName);
            if (m.TemplateId == Cycle) Require(prefix + TemplateContent.Schedule);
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
        if (path.Count(c => c == '/') > 48 || Path.GetFileName(path).ToLowerInvariant() is
            "player.lock" or "player-request.json" or "player-trace.json" or "ked-player.json" or "runtime.target.json")
            throw new InvalidDataException($"템플릿에 포함할 수 없는 파일입니다 · {path}");
    }
}

public sealed record TemplateBinding(string Format, string ProjectId, string TargetId, string TemplateId, string Version,
    string Fingerprint, int ContentVersion, int SaveVersion, string Story)
{
    public const string Protocol = "ked-player-selection/2";

    internal static TemplateBinding Read(byte[] bytes)
    {
        static bool Id(string id) => Guid.TryParseExact(id, "N", out var g) && g != Guid.Empty && id == g.ToString("N");
        var b = JsonSerializer.Deserialize<TemplateBinding>(bytes, PlayerTemplate.Json);
        if (b is not { Format: Protocol, ContentVersion: 1, SaveVersion: 1 } || !Id(b.ProjectId) || !Id(b.TargetId) ||
            b.ProjectId == b.TargetId || !TemplateManifest.ValidId(b.TemplateId) || !ToolVersion.TryParse(b.Version, out _) ||
            !TemplateManifest.Digest(b.Fingerprint))
            throw new InvalidDataException("작품의 템플릿 선택이 손상되었습니다. 백업한 ked-player.json을 복구하세요.");
        TemplateManifest.StoryName(b.Story);
        return b;
    }

    internal TemplateBinding NewCopy() => this with { ProjectId = Guid.NewGuid().ToString("N"), TargetId = Guid.NewGuid().ToString("N") };
}

public sealed record InstalledTemplate(TemplateManifest Manifest, string Fingerprint)
{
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

    internal static void Extra(string root, TemplateManifest manifest, DistributionStory data)
    {
        if (manifest.TemplateId == TemplateManifest.Cycle)
        {
            var chapters = new HashSet<string>(StringComparer.Ordinal);
            foreach (string file in data.Files.Where(f => f.EndsWith(KedProject.ProgressionSuffix, StringComparison.OrdinalIgnoreCase)))
            {
                using var input = File.OpenRead(ContentUnit.Resolve(root, file));
                using var doc = JsonDocument.Parse(input);
                if (doc.RootElement.GetProperty("ChapterId").GetString() is not { Length: > 0 } chapter || !chapters.Add(chapter))
                    throw new InvalidDataException("Cycle의 ChapterId가 없거나 중복됩니다.");
            }
            using var schedule = File.OpenRead(ContentUnit.Resolve(root, Schedule));
            using var records = JsonDocument.Parse(schedule);
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var row in records.RootElement.EnumerateArray())
            {
                if (row.GetProperty("Id").GetString() is not { Length: > 0 } id || !ids.Add(id) ||
                    row.GetProperty("ChapterId").GetString() is not { } chapter || !chapters.Contains(chapter))
                    throw new InvalidDataException("Cycle 일정 ID 또는 연결된 ChapterId를 확인하세요.");
            }
            if (ids.Count == 0) throw new InvalidDataException("Cycle 일정이 비었습니다.");
            data.Files.Add(Schedule);
        }
        foreach (string folder in new[] { "game/ui", "game/theme" })
        foreach (string file in DistributionStory.Walk(root, folder))
        {
            if (!file.StartsWith(folder + "/images/", StringComparison.Ordinal) || !file.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"지원하지 않는 화면 수정 자료입니다 · {file}");
            CastingMedia.Check(root, new(CastingKind.Background, file, file));
            data.Files.Add(file);
        }
    }
}
