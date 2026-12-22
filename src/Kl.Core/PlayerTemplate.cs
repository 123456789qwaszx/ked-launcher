using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Kl.Core;

/// <summary>작품과 함께 옮기는 Player 명세. 실행 경로와 명령줄을 받지 않는다.</summary>
public sealed record PlayerTemplate(string Format, string Id, string Version, string ProjectVersion, string? ExeSha256)
{
    public const string Protocol = "ked-player/1";
    public const string BuiltIn = "ked-presentation-runtime";
    internal const int Limit = 4096;
    internal static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        AllowDuplicateProperties = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        MaxDepth = 5,
        WriteIndented = true
    };

    [JsonIgnore] public ContentUnit Unit => new($"players/{Id}@{Version}.json");
    [JsonIgnore] public string Label => $"{Id} {Version}";

    internal static PlayerTemplate Standard(ToolVersion version) =>
        new(Protocol, BuiltIn, version.ToString(), PlayerMatch.Short(version), null);

    internal static bool ValidKey(string name)
    {
        if (!name.EndsWith(".json", StringComparison.Ordinal) || name[..^5].Split('@') is not [var id, var version])
            return false;
        return id.Length is > 0 and <= 48 && char.IsAsciiLetterOrDigit(id[0]) &&
            id.All(c => c is >= 'a' and <= 'z' or >= '0' and <= '9' or '-' or '_') &&
            ToolVersion.TryParse(version, out _);
    }

    internal void Validate()
    {
        Unit.Validate();
        if (Format != Protocol || !ToolVersion.TryParse(ProjectVersion + ".0", out _) ||
            !ToolVersion.TryParse(Version, out var version) ||
            (Id == BuiltIn ? this != Standard(version) :
                ExeSha256 is not { Length: 64 } || !ExeSha256.All(char.IsAsciiHexDigitLower)))
            throw new InvalidDataException("Player 규약, 버전, 프로젝트 호환 버전 또는 실행 파일 지문을 확인하세요.");
    }

    internal static PlayerTemplate Read(Stream input, ContentUnit unit)
    {
        if (input.Length > Limit || JsonSerializer.Deserialize<PlayerTemplate>(input, Json) is not { } value || value.Unit != unit)
            throw new InvalidDataException("Player 명세의 이름이나 크기를 확인하세요.");
        value.Validate();
        return value;
    }

    internal static PlayerTemplate Read(string root, ContentUnit unit)
    {
        unit.Validate();
        using var file = File.OpenRead(ContentUnit.Resolve(root, unit.Target));
        return Read(file, unit);
    }
}

public sealed record PlayerChoice(PlayerTemplate Template, string? Problem);
public sealed record PlayerSelection(PlayerTemplate? Template, string? Problem, string? Revision)
{
    // 선택 파일을 잃어도 템플릿 작품을 구형 Player 설정으로 보내지 않는다.
    public bool RequiresTemplate { get; init; }
    public TemplateBinding? Binding { get; init; }
    public InstalledTemplate? Package { get; init; }
}

public sealed partial class LauncherSession
{
    private const string RequiredSelection = "ked-template.required";
    private static bool CheckTemplateMarker(string folder)
    {
        string marker = ContentUnit.Resolve(folder, RequiredSelection);
        if (!Path.Exists(marker)) return false;
        if (new FileInfo(marker).Length > PlayerTemplate.Limit || File.ReadAllText(marker).Trim() != TemplateBinding.Protocol)
            throw new InvalidDataException("ked-template.required 표식을 작품 백업에서 복구하세요.");
        return true;
    }

    private static bool IsBound(byte[] bytes)
    {
        using var data = JsonDocument.Parse(bytes);
        return data.RootElement.ValueKind == JsonValueKind.Object &&
            data.RootElement.TryGetProperty("format", out var format) && format.ValueKind == JsonValueKind.String &&
            format.GetString() == TemplateBinding.Protocol;
    }

    private const string SelectionFile = "ked-player.json";
    private sealed record Selection(string Format, PlayerTemplate? Template);
    private sealed record LocalLink(PlayerTemplate Template, string Executable);

    private static string ExeHash(string path)
    {
        if (!Path.IsPathFullyQualified(path) || !path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith(@"\\", StringComparison.Ordinal) || !File.Exists(path))
            throw new InvalidDataException("이 PC의 Player 실행 파일(.exe)을 선택하세요.");
        ContentUnit.RejectLink(path);
        using var file = File.OpenRead(path);
        if (file.Length == 0) throw new InvalidDataException("빈 실행 파일입니다.");
        return Convert.ToHexStringLower(SHA256.HashData(file));
    }

    // 프로젝트/창고의 파일은 실행 경로의 출처가 될 수 없다.
    private string LinkFile(PlayerTemplate template) =>
        ContentUnit.Resolve(_paths.Root, $"player-links/{template.Id}@{template.Version}-{template.ProjectVersion}-{template.ExeSha256}.json");

    private void Link(PlayerTemplate template, string executable, string fingerprint)
    {
        template.Validate();
        if (template.Id == PlayerTemplate.BuiltIn || fingerprint != template.ExeSha256)
            throw new InvalidDataException("선택한 실행 파일이 이 Player의 지문과 다릅니다.");
        string file = LinkFile(template);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        string temp = file + "." + Guid.NewGuid().ToString("N");
        try
        {
            File.WriteAllBytes(temp, JsonSerializer.SerializeToUtf8Bytes(new LocalLink(template, executable), PlayerTemplate.Json));
            File.Move(temp, file, true);
        }
        finally { File.Delete(temp); }
    }

    public string? ConnectPlayer(PlayerTemplate template, string executable)
    {
        try { Link(template, executable, ExeHash(executable)); return null; }
        catch (Exception e) when (ContentError(e)) { return e.Message; }
    }

    public LibraryResult RegisterPlayer(string id, string version, string projectVersion, string executable)
    {
        try
        {
            var template = new PlayerTemplate(PlayerTemplate.Protocol, id, version, projectVersion, ExeHash(executable));
            Link(template, executable, template.ExeSha256!);
            return StorePlayer(template);
        }
        catch (Exception e) when (ContentError(e)) { return new(null, e.Message); }
    }

    public LibraryResult StorePlayer(PlayerTemplate template) => Register(stream =>
    {
        template.Validate();
        ContentPackage.PackPlayer(template, stream);
    });

    public IReadOnlyList<PlayerTemplate> InstalledTemplates() => PlayerTool is { } tool
        ? [.. _installed.List(tool).Select(i => PlayerTemplate.Standard(i.Version))] : [];

    // 배포와 같은 필수 파일 목록을 쓴다. 재생 준비 중에는 전체 게임 폴더를 열거하지 않는다.
    private static string CheckedRuntime(string path, PlayerTemplate template)
    {
        string folder = Path.GetDirectoryName(path)!;
        foreach (var file in RuntimeFiles(folder, Path.GetFileName(path), template, new(StringComparer.Ordinal), requiredOnly: true))
        {
            var info = new FileInfo(ContentUnit.Resolve(folder, file));
            if (!info.Exists || info.Length == 0)
                throw new InvalidDataException($"Player 필수 파일이 없거나 비었습니다 · {file}");
            if (file.EndsWith(".png", StringComparison.OrdinalIgnoreCase) && !HasPngHeader(info.FullName))
                throw new InvalidDataException($"Player 필수 PNG의 헤더가 손상되었습니다 · {file}");
        }
        return path;
    }

    // 외부 Player가 명시한 필수 그림만 확인한다. Unity 내부 리소스는 이 목록에 없다.
    private static bool HasPngHeader(string path)
    {
        using var input = File.OpenRead(path);
        if (input.Length < 33) return false;
        Span<byte> header = stackalloc byte[16];
        input.ReadExactly(header);
        return header.SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10, 0, 0, 0, 13, 73, 72, 68, 82 });
    }

    private string ResolvePlayer(PlayerTemplate template, string? wanted, bool verify)
    {
        template.Validate();
        ToolVersion.TryParse(template.ProjectVersion + ".0", out var api);
        if (wanted != null && PlayerMatch.Of(wanted, api) is { Ok: false })
            throw new InvalidDataException($"작품은 {wanted} 호환 Player가 필요합니다. 선택한 Player는 {template.ProjectVersion}까지 지원합니다.");
        if (template.Id == PlayerTemplate.BuiltIn)
        {
            if (PlayerTool is { } tool && _installed.List(tool).FirstOrDefault(i => i.Version.ToString() == template.Version) is { } installed &&
                ToolRunner.Executable(installed, out _) is { } path)
                return CheckedRuntime(path, template);
            throw new InvalidDataException($"도구 관리에서 Player {template.Version}을 설치하세요.");
        }
        string link = LinkFile(template);
        if (!File.Exists(link)) throw new InvalidDataException("이 PC에서 Player 실행 파일을 연결하세요.");
        using var file = File.OpenRead(link);
        if (file.Length > 32768 || JsonSerializer.Deserialize<LocalLink>(file, PlayerTemplate.Json) is not { } entry ||
            entry.Template != template || !File.Exists(entry.Executable) || verify && ExeHash(entry.Executable) != template.ExeSha256)
            throw new InvalidDataException("연결한 Player가 없거나 변경됐습니다. 실행 파일을 다시 확인하세요.");
        return CheckedRuntime(entry.Executable, template);
    }

    public string? PlayerProblem(PlayerTemplate template, string? wanted = null)
    {
        try { ResolvePlayer(template, wanted, false); return null; }
        catch (Exception e) when (ContentError(e)) { return e.Message; }
    }

    public LibraryList<PlayerChoice> ProjectPlayers(ProjectView project)
    {
        var contents = ProjectContents(project.Folder);
        List<string> errors = [.. contents.Problems];
        List<PlayerChoice> items = [];
        foreach (var unit in contents.Items.Where(u => u.IsPlayer))
        {
            try
            {
                var spec = PlayerTemplate.Read(project.Folder, unit);
                items.Add(new(spec, PlayerProblem(spec, project.Player)));
            }
            catch (Exception e) when (ContentError(e)) { errors.Add($"{unit.Name} · {e.Message}"); }
        }
        if (SelectedPlayer(project) is { Template: { } active } && active.Id != PlayerTemplate.BuiltIn &&
            !items.Any(i => i.Template == active))
            errors.Add("현재 선택한 명세가 작품 목록에 없습니다. 보관함에서 다시 꺼내거나 기본값을 사용하세요.");
        foreach (var template in InstalledTemplates())
            if (!items.Any(i => i.Template == template)) items.Add(new(template, PlayerProblem(template, project.Player)));
        return new(items, errors);
    }

    private static byte[] SelectionBytes(PlayerTemplate? template) =>
        JsonSerializer.SerializeToUtf8Bytes(new Selection("ked-player-selection/1", template), PlayerTemplate.Json);

    private PlayerSelection SelectionOf(ProjectView project, bool verify, out string? executable, bool refreshEditor = false)
    {
        executable = null;
        string? revision = null;
        PlayerTemplate? template = null;
        TemplateBinding? binding = null;
        bool required = false;
        try
        {
            string file = ContentUnit.Resolve(project.Folder, SelectionFile);
            required = Path.Exists(ContentUnit.Resolve(project.Folder, RequiredSelection));
            if (required && !File.Exists(file))
                throw new InvalidDataException("작품 백업에서 ked-player.json을 복구하세요.");
            if (!Path.Exists(file) && !required) return new(null, null, null);
            using var input = File.OpenRead(file);
            if (input.Length > PlayerTemplate.Limit) throw new InvalidDataException("선택 파일이 너무 큽니다.");
            byte[] bytes = new byte[input.Length];
            input.ReadExactly(bytes);
            revision = CastingFile.Hash(bytes);
            required = required || IsBound(bytes);
            if (required)
            {
                CheckTemplateMarker(project.Folder);
                binding = TemplateBinding.Read(bytes);
                var package = _templates.Read(binding.TemplateId, binding.Version, binding.Fingerprint, verify, refreshEditor);
                package.Check(project, binding);
                executable = ContentUnit.Resolve(_templates.Folder(binding.TemplateId, binding.Version), package.Manifest.Executable);
                return new(null, null, revision) { RequiresTemplate = true, Binding = binding, Package = package };
            }
            if (JsonSerializer.Deserialize<Selection>(bytes, PlayerTemplate.Json) is not { Format: "ked-player-selection/1" } selection)
                throw new InvalidDataException("선택 파일 형식을 확인하세요.");
            if (selection.Template is { } selected)
            {
                selected.Validate();
                template = selected;
                executable = ResolvePlayer(template, project.Player, verify);
            }
            return new(template, null, revision);
        }
        catch (Exception e) when (CastingError(e))
        {
            if (required && binding == null)
                return new(null, "작품의 템플릿 선택을 읽지 못했습니다. 같은 작품의 백업에서 ked-player.json과 ked-template.required를 복구하세요.", revision)
                    { RequiresTemplate = true };
            return new(template, $"Player 선택 오류 · {e.Message} · 선택 백업을 복구하거나 같은 판을 다시 설치하세요.", revision)
                { RequiresTemplate = required, Binding = binding };
        }
    }

    public PlayerSelection SelectedPlayer(ProjectView project) => SelectionOf(project, false, out _);

    public string? SelectPlayer(ProjectView project, PlayerSelection previous, PlayerTemplate? template)
    {
        try
        {
            EnsureProject(project.Folder);
            if (Path.Exists(ContentUnit.Resolve(project.Folder, RequiredSelection)) || SelectedPlayer(project).RequiresTemplate)
                return "템플릿 작품은 같은 게임의 판만 변경할 수 있습니다. 다른 게임은 새 작품으로 만드세요.";
            if (_player.Busy(project.Folder)) return "실행 중인 Player를 닫고 다시 선택하세요.";
            var current = KedProject.Read(project.Folder).Project;
            if (current == null || current.Player != project.Player || SelectedPlayer(current).Revision != previous.Revision)
                return "작품 또는 Player 선택이 바뀌었습니다. 창을 다시 여세요.";
            if (template != null)
            {
                ResolvePlayer(template, current.Player, true);
                if (template.Id != PlayerTemplate.BuiltIn && PlayerTemplate.Read(project.Folder, template.Unit) != template)
                    return "작품의 Player 명세가 바뀌었습니다.";
            }
            else
            {
                var fallback = DefaultTarget(current);
                // 깨진 선택 파일을 비워 복구할 때는 미설치 상태도 허용한다.
                if (fallback.Status.Problem is { } error && !(fallback.Missing && previous.Problem != null))
                    return error;
            }
            using var batch = new CastingBatch(project.Folder);
            string temp = Path.Combine(batch.Root, SelectionFile);
            File.WriteAllBytes(temp, SelectionBytes(template));
            batch.Add(temp, ContentUnit.Resolve(project.Folder, SelectionFile), previous.Revision);
            if (_player.Busy(current.Folder)) return "실행 중인 Player를 닫고 다시 선택하세요.";
            batch.Commit();
            return null;
        }
        catch (Exception e) when (ContentError(e)) { return e.Message; }
    }
}
