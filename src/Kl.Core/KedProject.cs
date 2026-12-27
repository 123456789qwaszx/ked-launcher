using System.Text;
using System.Text.Json;

namespace Kl.Core;

public sealed record ProjectTemplate(string Id, string Version, string Fingerprint, int ContentVersion, int SaveVersion)
{
    internal static ProjectTemplate From(InstalledTemplate package) =>
        new(package.Manifest.TemplateId, package.Manifest.Version, package.Fingerprint,
            package.Manifest.ContentVersion, package.Manifest.SaveVersion);
}

public sealed record ProjectManifest(string Format, string ProjectId, string Name, ProjectTemplate Template)
{
    internal static ProjectManifest New(string name, ProjectTemplate template) =>
        new("ked-project/2", Guid.NewGuid().ToString("N"), name, template);

    internal void Validate()
    {
        if (Format != "ked-project/2" || !Guid.TryParseExact(ProjectId, "N", out var id) ||
            id == Guid.Empty || id.ToString("N") != ProjectId || string.IsNullOrWhiteSpace(Name) ||
            !TemplateBinding.ValidId(Template.Id) || !ToolVersion.TryParse(Template.Version, out _) ||
            !TemplateBinding.Digest(Template.Fingerprint) || Template.ContentVersion < 1 || Template.SaveVersion < 1)
            throw new InvalidDataException("ked-project/2 작품 ID, 이름과 템플릿 정보를 확인하세요.");
    }

    internal byte[] Bytes()
    {
        Validate();
        return JsonSerializer.SerializeToUtf8Bytes(this, ContractJson.Options);
    }

    internal TemplateBinding Binding => new(ProjectId, Template.Id,
        Template.Version, Template.Fingerprint, Template.ContentVersion, Template.SaveVersion);
}

public sealed record ProjectStory(string Folder, string? Manuscript, bool HasStaging, bool HasGame, bool HasDialogue)
{
    public bool CanStage => HasStaging || HasDialogue;
}

public sealed record ProjectView(string Folder, ProjectManifest Manifest, ProjectStory? Story, IReadOnlyList<string> MotionFiles)
{
    public string Name => Manifest.Name;
    public string ProjectId => Manifest.ProjectId;
    public ProjectTemplate Template => Manifest.Template;
}

/// <summary>읽은 결과 — 읽었으면 <paramref name="Project"/>, 못 읽었으면 <paramref name="Problem"/>에 까닭.</summary>
public sealed record ProjectRead(ProjectView? Project, string? Problem)
{
    public string[] SourceWarnings { get; init; } = [];
    public string? SourceProblem { get; init; }
    /// <summary>「견본 새로 받기」가 옛 견본을 옮겨 남긴 자리 — 그 밖에는 <c>null</c>.</summary>
    public string? Kept { get; init; }
}

public static class KedProject
{
    public const string FileName = "ked-project.json";

    public const string FormatPrefix = "ked-project/";

    /// <summary>이 런처가 아는 프로젝트 파일의 판.</summary>
    public const int KnownFormat = 2;
    public const string StoryFolderName = "story";
    public const string ManuscriptFile = "project.vnproject.json";
    public const string GameFolderName = "game";
    public const string ScriptFolder = "game/script";

    public const string MotionsFolderName = "motions";

    public const string StagingFolderName = "staging";

    /// <summary>사람이 넣는 그림이 든 곳 — 플레이어 0.2부터 읽는다(런타임 docs/PLAN_player.md §5.2).</summary>
    public const string AssetsFolderName = "assets";

    /// <summary><c>assets/</c> 아래의 종류 폴더 — 새 프로젝트에 빈 채로 세운다(배경 · 초상 · 이모지 · 컷인 판 · 팝업 · 소리 — 소리는 플레이어 0.3부터).</summary>
    public static readonly IReadOnlyList<string> AssetKindFolderNames = ["backgrounds", "portraits", "emojis", "cutin-panels", "popups", "audio"];

    public const string ManuscriptSuffix = ".vnproject.json";

    public const string MotionAuthoringSuffix = ".motion-authoring.json";

    internal const string ProgressionSuffix = ".progression.json";

    // 프로젝트를 복사할 때 두고 가는 것 — 플레이어와 툴이 주고받는 PC마다의 파일(런타임 docs/PLAN_player.md §5).
    private static readonly string[] PerMachineFiles = ["player.log", "player-request.json", "player.lock"];
    private const string TempSuffix = ".tmp";

    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

    /// <summary>그 폴더가 든 프로젝트 — 그 폴더에서 위로 올라가며 프로젝트 파일을 찾는다. 프로젝트 밖이면 <c>null</c>.</summary>
    public static string? Find(string folder)
    {
        try
        {
            for (string? current = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)); current is not null; current = Path.GetDirectoryName(current))
            {
                if (File.Exists(Path.Combine(current, FileName)))
                {
                    return current;
                }
            }
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            // 경로로 읽을 수 없는 글이다 — 프로젝트가 아니다.
        }

        return null;
    }

    /// <summary>프로젝트 폴더(뿌리)를 읽는다. 던지지 않는다 — 못 읽으면 까닭을 돌려준다.</summary>
    public static ProjectRead Read(string project)
    {
        try
        {
            string file = ContentUnit.Resolve(project, FileName);
            if (!File.Exists(file)) return new(null, $"프로젝트에 {FileName} 파일이 없습니다.");
            if (new FileInfo(file).Length > 65536) return new(null, "프로젝트 명세가 너무 큽니다.");
            var manifest = Parse(File.ReadAllBytes(file));
            return new(View(project, manifest), null);
        }
        catch (Exception e) when (e is JsonException or InvalidDataException or IOException or UnauthorizedAccessException or ArgumentException)
        {
            return new(null, $"제작 프로젝트를 열 수 없습니다 · {e.Message}");
        }
    }

    internal static ProjectManifest Parse(byte[] bytes)
    {
        var data = JsonSerializer.Deserialize<ProjectManifest>(bytes, ContractJson.Options)
            ?? throw new InvalidDataException("프로젝트 명세가 비어 있습니다.");
        data.Validate();
        return data;
    }

    internal static bool IsRetiredYarn(string path) =>
        path.EndsWith(".retired.yarn", StringComparison.OrdinalIgnoreCase);

    internal static bool HasActiveYarn(string folder) =>
        Directory.Exists(folder) && Directory.EnumerateFiles(folder, "*.yarn").Any(path => !IsRetiredYarn(path));

    internal static ProjectView View(string root, ProjectManifest manifest)
    {
        string folder = ContentUnit.Resolve(root, StoryFolderName);
        string manuscript = ContentUnit.Resolve(root, "story/" + ManuscriptFile);
        bool HasFiles(string relative, string pattern)
        {
            string path = ContentUnit.Resolve(root, relative);
            return Directory.Exists(path) && Directory.EnumerateFiles(path, pattern).Any();
        }
        bool game = File.Exists(ContentUnit.Resolve(root, ScriptFolder + "/index.json")) &&
            HasFiles(ScriptFolder, "*" + ProgressionSuffix) && HasActiveYarn(ContentUnit.Resolve(root, ScriptFolder));
        ProjectStory? story = !Directory.Exists(folder) && !Directory.Exists(Path.Combine(root, ScriptFolder))
            ? null : new(folder, File.Exists(manuscript) ? manuscript : null,
                HasActiveYarn(ContentUnit.Resolve(root, "story/staging")), game,
                HasActiveYarn(ContentUnit.Resolve(root, "story/exported/yarn")));
        return new(root, manifest, story, ReadMotionFiles(root));
    }

    public static string? ManuscriptProblem(ProjectView project)
    {
        try
        {
            string folder = ContentUnit.Resolve(project.Folder, StoryFolderName);
            string game = ContentUnit.Resolve(project.Folder, ScriptFolder);
            return File.Exists(folder) || Directory.Exists(folder) && Directory.EnumerateFileSystemEntries(folder).Any()
                || Path.Exists(game) || Directory.Exists(Path.Combine(project.Folder, "stories"))
                ? "기존 원고 또는 재생 자료가 있습니다. 원고를 복구한 뒤 다시 여세요." : null;
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException) { return e.Message; }
    }

    private static List<string> ReadMotionFiles(string project)
    {
        string motions = Path.Combine(project, MotionsFolderName);

        return Directory.Exists(motions)
            ? [.. Directory.GetFiles(motions, "*" + MotionAuthoringSuffix)
                .Where(path => path.EndsWith(MotionAuthoringSuffix, StringComparison.OrdinalIgnoreCase))
                .Order(StringComparer.OrdinalIgnoreCase)]
            : [];
    }

    public static string? Create(string folder, ProjectTemplate template)
    {
        try
        {
            string project = Path.GetFullPath(folder);

            if (Find(project) is { } outer)
            {
                return outer == Path.TrimEndingDirectorySeparator(project)
                    ? "이미 프로젝트다 — 이 폴더에 ked-project.json이 있다"
                    : $"프로젝트 안에는 프로젝트를 만들지 않는다 — 바깥 폴더가 프로젝트다: {outer}";
            }

            foreach (string taken in new[] { StoryFolderName, "stories", GameFolderName, AssetsFolderName, ".gitignore", ".gitattributes" })
            {
                if (Directory.Exists(Path.Combine(project, taken)) || File.Exists(Path.Combine(project, taken)))
                {
                    return $"이 폴더에 이미 {taken}이(가) 있다 — 빈 폴더를 고른다";
                }
            }

            var manifest = ProjectManifest.New(Path.GetFileName(Path.TrimEndingDirectorySeparator(project)), template);
            byte[] bytes = manifest.Bytes();
            Directory.CreateDirectory(project);
            using (var file = new FileStream(Path.Combine(project, FileName), FileMode.CreateNew)) file.Write(bytes);
            File.WriteAllText(Path.Combine(project, ".gitignore"), GitIgnore, Utf8);
            File.WriteAllText(Path.Combine(project, ".gitattributes"), GitAttributes, Utf8);
            return null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or InvalidDataException or JsonException)
        {
            return exception.Message;
        }
    }

    /// <summary>
    /// 견본 프로젝트를 복사한다(docs/SPEC.md §8.5) — <paramref name="source"/>(깐 플레이어 곁의 견본)를 <paramref name="destination"/>에.
    /// 받는 폴더가 이미 있으면 손대지 않는다. PC마다의 파일(기록 · 요청 · 잠금 · 임시 파일)은 두고 간다. 못 하면 까닭을 돌려준다.
    /// </summary>
    public static string? CopySample(string source, string destination)
    {
        try
        {
            if (!File.Exists(Path.Combine(source, FileName)))
            {
                return $"견본이 없다 — {source}";
            }

            if (Directory.Exists(destination) || File.Exists(destination))
            {
                return $"이미 있다 — {destination}";
            }

            if (Find(Path.GetDirectoryName(Path.GetFullPath(destination)) ?? destination) is { } outer)
            {
                return $"프로젝트 안에는 받지 않는다 — {outer}";
            }
            if (Read(source).Project is not { } original) return "견본 명세를 확인하세요.";
            var full = Path.GetFullPath(destination);
            if (full.StartsWith(Path.TrimEndingDirectorySeparator(Path.GetFullPath(source)) + Path.DirectorySeparatorChar,
                StringComparison.OrdinalIgnoreCase)) return "견본 밖에 저장하세요.";
            void CopyFolder(string from, string to)
            {
                ContentUnit.RejectLink(from);
                Directory.CreateDirectory(to);
                foreach (var entry in Directory.EnumerateFileSystemEntries(from))
                {
                    string name = Path.GetFileName(entry);
                    if (name.Equals(".ked", StringComparison.OrdinalIgnoreCase) ||
                        name.EndsWith(TempSuffix, StringComparison.OrdinalIgnoreCase) ||
                        PerMachineFiles.Contains(name, StringComparer.OrdinalIgnoreCase)) continue;
                    ContentUnit.RejectLink(entry);
                    string target = Path.Combine(to, name);
                    if (Directory.Exists(entry)) CopyFolder(entry, target);
                    else File.Copy(entry, target);
                }
            }
            CopyFolder(source, destination);
            StorySync.CheckCurrent(destination);
            File.WriteAllBytes(Path.Combine(destination, FileName), ProjectManifest.New(original.Name, original.Template).Bytes());
            StorySync.RenameCopy(destination);
            return null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or InvalidDataException or JsonException)
        {
            return exception.Message;
        }
    }

    // 견본 프로젝트(런타임 sample-project)의 것과 같다 — 툴이 쓰는 글은 LF이고, PC마다의 파일은 올리지 않는다.
    private const string GitIgnore =
        "# 플레이어와 툴이 주고받는 파일 — Git에 올리지 않는다.\n" +
        "# 기록(켤 때마다 새로 쓴다)\n" +
        ".ked/\n" +
        "player.log\n" +
        "# 툴이 플레이어에게 보내는 요청\n" +
        "player-request.json\n" +
        "# 켜져 있음의 표시 — 플레이어가 도는 동안 쥔다\n" +
        "player.lock\n" +
        "# 툴이 한 번에 바꿔 쓰려고 잠깐 두는 파일\n" +
        "*.tmp\n";

    private const string GitAttributes =
        "# 툴이 쓰고 읽는 글은 줄 끝이 LF다 — 툴은 마지막으로 쓴 파일의 지문(바이트)을 적어 둔다.\n" +
        "*.yarn text eol=lf\n" +
        "*.json text eol=lf\n";
}
