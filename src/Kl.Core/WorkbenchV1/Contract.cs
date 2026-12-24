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
        return new(path, Convert.ToHexString(SHA256.HashData(stream)));
    }

    public void Verify()
    {
        Start.CheckPath(Path);
        if (Capture(Path) != this) throw new InvalidDataException("실행 파일이 변경되었습니다. 런처에서 다시 확인하세요.");
    }
}

public sealed record Tool(string Role, string Id, string Label, string? Version, string? Target,
    Binary? Program, string? Problem, Binary? Composer = null);

public sealed record Start(int Version, string Id, long Expires, string Root, string Name, string? Story,
    string Settings, bool Follow, string Template, string Detail, string? Problem, Binary? Player,
    string[] Features, string? Binding, string? SelectionHash, Tool[] Tools, bool OpenHome = true)
{
    public static long Now => DateTimeOffset.UtcNow.ToUnixTimeSeconds();
    public static string NewId() => Guid.NewGuid().ToString("N");
    public static void CheckPath(string path)
    {
        if (!Path.IsPathFullyQualified(path) || Path.GetFullPath(path) != path)
            throw new InvalidDataException("절대 경로를 확인하세요.");
        for (string? p = path; p != null; p = Path.GetDirectoryName(p))
            if ((Directory.Exists(p) || File.Exists(p)) && File.GetAttributes(p).HasFlag(FileAttributes.ReparsePoint))
                throw new InvalidDataException("연결된 경로는 사용할 수 없습니다.");
    }

    public void Validate()
    {
        if (Version != 1 || !Guid.TryParseExact(Id, "N", out _) || Expires <= Now || Expires > Now + 120 ||
            string.IsNullOrWhiteSpace(Name) || Tools.Length > 32 || Tools.Select(t => t.Role).Distinct().Count() != Tools.Length ||
            Story != null && (Story.Length == 0 || Story is "." or ".." || Story.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0))
            throw new InvalidDataException("실행 정보가 만료되었거나 올바르지 않습니다.");
        CheckPath(Root);
        CheckPath(Settings);
        CheckPath(Path.Combine(Root, "ked-project.json"));
        if (!File.Exists(Path.Combine(Root, "ked-project.json"))) throw new InvalidDataException("작품 폴더를 확인하세요.");
        foreach (var t in Tools)
        {
            if (string.IsNullOrWhiteSpace(t.Role)) throw new InvalidDataException();
            if (t.Target == null) continue;
            CheckPath(t.Target);
            var relative = Path.GetRelativePath(Root, t.Target);
            if (relative == ".." || relative.StartsWith(".." + Path.DirectorySeparatorChar) || Path.IsPathRooted(relative))
                throw new InvalidDataException("작품 밖의 파일은 열 수 없습니다.");
        }
    }

    public const string Ticket = "KED_WORKBENCH_TICKET";

    public static Start Read(string path, string? ticket)
    {
        CheckPath(path);
        using var stream = File.OpenRead(path);
        if (stream.Length is <= 0 or > Wire.Limit) throw new InvalidDataException();
        var bytes = new byte[stream.Length];
        stream.ReadExactly(bytes);
        if (Convert.ToHexString(SHA256.HashData(bytes)) != ticket) throw new InvalidDataException("실행 정보를 다시 확인하세요.");
        var start = JsonSerializer.Deserialize<Start>(bytes, Wire.Json) ?? throw new InvalidDataException();
        start.Validate();
        return start;
    }
}

public sealed record Command(string Session, string Action, string? Value = null, Tool? Tool = null,
    string? Request = null, long Deadline = 0, int Version = 1);
public sealed record Status(string Session, string Root, bool Visible, string Game, bool Saving,
    bool Editors, bool Modal, string Result = "ok", int[]? Keys = null, int Pid = 0, Tool? Resolved = null);

public static class Wire
{
    public const int Limit = 131072;
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.General)
    {
        RespectRequiredConstructorParameters = true, RespectNullableAnnotations = true,
        AllowDuplicateProperties = false, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        MaxDepth = 10
    };
    public static string Pipe(string settings, bool launcher = false) =>
        (launcher ? "ked-launcher-wb1-" : "ked-workbench-v1-") +
        Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(settings)))[..24];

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
