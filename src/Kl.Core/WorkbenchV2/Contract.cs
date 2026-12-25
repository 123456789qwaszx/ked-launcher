using System.Buffers.Binary;
using System.IO.Pipes;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Ked.Workbench;

public sealed record Binary(string Path, string Hash)
{
    public static Binary Capture(string path)
    {
        using var stream = File.OpenRead(path);
        return new(path, Convert.ToHexStringLower(SHA256.HashData(stream)));
    }

    public void Verify()
    {
        Start.CheckPath(Path);
        if (Capture(Path) != this) throw new InvalidDataException("실행 파일이 변경되었습니다. 런처에서 다시 확인하세요.");
    }
}

public sealed record Tool(string Role, string Id, string Label, string Version, Binary? Program, string? Problem, Binary? Composer)
{
    public void Validate()
    {
        if (Role is not ("writer" or "stager" or "assets") || !Start.Key(Id) || !Start.SemVer(Version) ||
            string.IsNullOrWhiteSpace(Label) || Composer != null && Role != "stager" ||
            (Program == null ? string.IsNullOrWhiteSpace(Problem) : Problem != null))
            throw new InvalidDataException("도구 정보를 확인하세요.");
        Program?.Verify();
        Composer?.Verify();
    }
}

public sealed record Template(string Id, string Version, string Fingerprint, int ContentVersion, int SaveVersion);
public sealed record Manifest(string Format, string ProjectId, string Name, Template Template);

public sealed record Start(int Version, string Id, long Expires, string Root, string ProjectId, string ProjectHash,
    string Settings, bool Follow, bool OpenHome, Binary? Player, string[] Features, string? Problem, Tool[] Tools)
{
    internal static bool Key(string s) => System.Text.RegularExpressions.Regex.IsMatch(s, @"^[a-zA-Z0-9_-]+\z");
    internal static bool SemVer(string s) => System.Text.RegularExpressions.Regex.IsMatch(s, @"^[0-9]+\.[0-9]+\.[0-9]+\z");
    internal static bool ValidId(string? s) => Guid.TryParseExact(s,"N",out var id) && id != Guid.Empty && s == id.ToString("N");

    public Manifest CheckProject()
    {
        var path = Path.Combine(Root,"ked-project.json");
        CheckPath(path);
        var data = File.ReadAllBytes(path);
        if (Convert.ToHexStringLower(SHA256.HashData(data)) != ProjectHash)
            throw new InvalidDataException("작품 정보가 변경되었습니다. 런처에서 다시 여세요.");
        var project = JsonSerializer.Deserialize<Manifest>(data, Wire.Json) ?? throw new InvalidDataException();
        var t = project.Template;
        if (project.Format != "ked-project/2" || !ValidId(ProjectId) || project.ProjectId != ProjectId ||
            string.IsNullOrWhiteSpace(project.Name) || !Key(t.Id) || !SemVer(t.Version) ||
            t.ContentVersion < 1 || t.SaveVersion < 1 || t.Fingerprint.Length != 64 || !t.Fingerprint.All(char.IsAsciiHexDigitLower))
            throw new InvalidDataException("작품 명세를 확인하세요.");
        return project;
    }

    public static long Now => DateTimeOffset.UtcNow.ToUnixTimeSeconds();
    public static string NewId() => Guid.NewGuid().ToString("N");
    public static void CheckPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || path.StartsWith('\\') || Path.EndsInDirectorySeparator(path) ||
            path.Skip(2).Contains(':') || path.Split(Path.DirectorySeparatorChar).Any(x => x.EndsWith('.') || x.EndsWith(' ')) ||
            !Path.IsPathFullyQualified(path) || Path.GetFullPath(path) != path)
            throw new InvalidDataException("절대 경로를 확인하세요.");
        for (string? p = path; p != null; p = Path.GetDirectoryName(p))
            if ((Directory.Exists(p) || File.Exists(p)) && File.GetAttributes(p).HasFlag(FileAttributes.ReparsePoint))
                throw new InvalidDataException("연결된 경로는 사용할 수 없습니다.");
    }

    public void Validate()
    {
        if (Version != 2 || !ValidId(Id) || Expires <= Now || Tools.Length is < 1 or > 3 ||
            Tools.Any(t => t == null) || Tools.Select(t => t.Role).Distinct().Count() != Tools.Length ||
            Features.Distinct().Count() != Features.Length ||
            Features.Any(f => f is not ("studioHome" or "distributionHome" or "display" or "previewStart" or "previewLine" or "seek" or "stand" or "replaceText" or "schedule")) ||
            (Player == null ? string.IsNullOrWhiteSpace(Problem) || Features.Length != 0 || OpenHome : Problem != null))
            throw new InvalidDataException("실행 정보가 만료되었거나 올바르지 않습니다.");
        CheckPath(Root);
        CheckPath(Settings);
        CheckProject();
        Player?.Verify();
        foreach (var tool in Tools) tool.Validate();
    }

    public const string Ticket = "KED_WORKBENCH_TICKET";

    public static Start Read(string path, string? ticket)
    {
        CheckPath(path);
        using var stream = File.OpenRead(path);
        if (stream.Length is <= 0 or > Wire.Limit) throw new InvalidDataException();
        var bytes = new byte[stream.Length];
        stream.ReadExactly(bytes);
        if (Convert.ToHexStringLower(SHA256.HashData(bytes)) != ticket) throw new InvalidDataException("실행 정보를 다시 확인하세요.");
        var start = JsonSerializer.Deserialize<Start>(bytes, Wire.Json) ?? throw new InvalidDataException();
        start.Validate();
        if (OperatingSystem.IsWindows() && !System.Security.Principal.WindowsIdentity.GetCurrent().User!.Equals(
            new FileInfo(path).GetAccessControl().GetOwner(typeof(System.Security.Principal.SecurityIdentifier))))
            throw new InvalidDataException("세션 파일 소유자가 다릅니다.");
        var folder = Path.Combine(Path.GetTempPath(),"ked-workbench-v2");
        CheckPath(folder);
        Directory.CreateDirectory(folder);
        using var consumed = new FileStream(Path.Combine(folder,start.Id), FileMode.CreateNew, FileAccess.Write, FileShare.None);
        return start;
    }
}

public sealed record Payload(string? Value = null, long Deadline = 0);
public sealed record Command(int Version, string? Session, string? ProjectId, string Request, string Action, Payload Payload)
{
    [JsonIgnore] public string? Value => Payload.Value;
    [JsonIgnore] public long Deadline => Payload.Deadline;
}
public sealed record Response(int Version, string? Session, string? ProjectId, string Request, bool Ok, Status? Result, string? Problem);
public sealed record Status(string Session, string ProjectId, string ProjectHash, string Root, bool Visible, string Game, bool Saving,
    bool Editors, bool Modal, string Result = "ok", int[]? Keys = null, int Pid = 0, Tool? Resolved = null);

public static class Wire
{
    public const int Limit = 131072;
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.General)
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase, RespectRequiredConstructorParameters = true, RespectNullableAnnotations = true,
        AllowDuplicateProperties = false, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        MaxDepth = 10
    };
    public static string Pipe(string settings, bool launcher = false) =>
        (launcher ? "ked-launcher-wb2-" : "ked-workbench-v2-") +
        Convert.ToHexStringLower(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(settings)))[..24];

    public static async Task Write<T>(Stream stream, T value, CancellationToken stop)
    {
        var data = JsonSerializer.SerializeToUtf8Bytes(value, Json);
        if (data.Length > Limit) throw new InvalidDataException();
        byte[] head = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(head, data.Length);
        await stream.WriteAsync(head, stop);
        await stream.WriteAsync(data, stop);
    }

    public static async Task<T> Read<T>(Stream stream, CancellationToken stop)
    {
        byte[] head = new byte[4];
        await stream.ReadExactlyAsync(head, stop);
        int length = BinaryPrimitives.ReadInt32LittleEndian(head);
        if (length is < 1 or > Limit) throw new InvalidDataException();
        var data = new byte[length];
        await stream.ReadExactlyAsync(data, stop);
        return JsonSerializer.Deserialize<T>(data, Json) ?? throw new InvalidDataException();
    }
}
