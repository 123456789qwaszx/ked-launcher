using System.Buffers.Binary;
using System.IO.Pipes;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Ked.Workspace;

// 독립 배포판 간 계약 1. 세션은 자식 프로세스 하나에만 환경으로 전달한다.
internal sealed record WorkspaceCall(int Version, string Session, string Request, string Role, string Target,
    string Command, string? Value, long Revision, long Deadline);
internal sealed record WorkspaceReply(WorkspaceCall Call, string Instance, string Result, string[] Features);

internal sealed class WorkspaceWire(string session, string role, string target)
{
    internal const string Variable = "KED_WORKSPACE_SESSION";
    internal static string NewId() => Guid.NewGuid().ToString("N");
    internal static string? Take()
    {
        var key = Environment.GetEnvironmentVariable(Variable);
        Environment.SetEnvironmentVariable(Variable, null);
        return Guid.TryParseExact(key, "N", out _) ? key : null;
    }

    // 경로 자체는 전송하지 않는다. writer는 원고, stager는 이야기, assets는 작품이 기준이다.
    private static string Identity(string path)
    {
        string normalized = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        if (OperatingSystem.IsWindows()) normalized = normalized.ToUpperInvariant();
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(normalized)));
    }

    private string Pipe => "ked-editor-" + IdentityToken(session);
    private static string IdentityToken(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)))[..32];
    private readonly string _instance = NewId();
    private readonly HashSet<string> _seen = [];
    private string? _peer;
    private static long Now => Environment.TickCount64;

    private static async Task Write<T>(Stream stream, T data, CancellationToken token)
    {
        byte[] payload = JsonSerializer.SerializeToUtf8Bytes(data);
        if (payload.Length > 4096) throw new InvalidDataException();
        var frame = new byte[4 + payload.Length];
        BinaryPrimitives.WriteInt32LittleEndian(frame, payload.Length);
        payload.CopyTo(frame, 4);
        await stream.WriteAsync(frame, token);
    }

    private static async Task<T> Read<T>(Stream stream, CancellationToken token)
    {
        byte[] head = new byte[4];
        await stream.ReadExactlyAsync(head, token);
        int size = BinaryPrimitives.ReadInt32LittleEndian(head);
        if (size is < 1 or > 4096) throw new InvalidDataException();
        byte[] payload = new byte[size];
        await stream.ReadExactlyAsync(payload, token);
        return JsonSerializer.Deserialize<T>(payload) ?? throw new InvalidDataException();
    }

    internal WorkspaceCall Create(string command, string? value = null, long revision = 0, int timeout = 3000)
        => new(1, session, NewId(), role, Identity(target), command, value, revision, Now + timeout);

    internal async Task<WorkspaceReply?> Send(WorkspaceCall call)
    {
        if (call.Deadline <= Now || call.Deadline > Now + (role == "save" ? 55000 : 10000)) return null;
        using var limit = new CancellationTokenSource(TimeSpan.FromMilliseconds(Math.Max(1, call.Deadline - Now)));
        try
        {
            using var pipe = new NamedPipeClientStream(".", Pipe, PipeDirection.InOut,
                PipeOptions.CurrentUserOnly | PipeOptions.Asynchronous);
            await pipe.ConnectAsync(limit.Token);
            await Write(pipe, call, limit.Token);
            var reply = await Read<WorkspaceReply>(pipe, limit.Token);
            if (reply.Call != call || Now >= call.Deadline || !Guid.TryParseExact(reply.Instance, "N", out _) ||
                reply.Features == null || (_peer != null && _peer != reply.Instance)) return null;
            _peer = reply.Instance;
            return reply;
        }
        catch (Exception e) when (Recoverable(e)) { return null; }
    }

    private static bool Recoverable(Exception e) => e is IOException or UnauthorizedAccessException or
        OperationCanceledException or InvalidDataException or JsonException or InvalidOperationException or TimeoutException;

    internal async Task Serve(string[] features, Func<WorkspaceCall, Task<string>> run, CancellationToken stop)
    {
        // 대기 소켓을 유지해 직전 응답 직후 도착한 다음 연결을 잃지 않는다.
        using var pipe = new NamedPipeServerStream(Pipe, PipeDirection.InOut, 1, PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        while (!stop.IsCancellationRequested)
        {
            try
            {
                await pipe.WaitForConnectionAsync(stop).ConfigureAwait(false);
                using var limit = CancellationTokenSource.CreateLinkedTokenSource(stop);
                limit.CancelAfter(role == "save" ? 55000 : 10000);
                var call = await Read<WorkspaceCall>(pipe, limit.Token).ConfigureAwait(false);
                if (call.Version != 1 || call.Session != session || call.Role != role || call.Target != Identity(target)
                    || !Guid.TryParseExact(call.Request, "N", out _) || call.Deadline <= Now || call.Deadline > Now + (role == "save" ? 55000 : 10000)
                    || call.Value?.Length > 256 || call.Revision < 0) continue;
                string result;
                if (!_seen.Add(call.Request)) result = "duplicate";
                else if (!features.Contains(call.Command)) result = "unsupported";
                else result = await run(call).WaitAsync(limit.Token).ConfigureAwait(false);
                if (call.Deadline > Now)
                    await Write(pipe, new WorkspaceReply(call, _instance, result, features), limit.Token).ConfigureAwait(false);
            }
            catch (Exception e) when (Recoverable(e))
            {
                if (!stop.IsCancellationRequested) await Task.Delay(50).ConfigureAwait(false);
            }
            finally
            {
                try { pipe.Disconnect(); }
                catch (Exception e) when (Recoverable(e)) { }
            }
        }
    }

    internal bool Matches(string? current) => current != null && Identity(current) == Identity(target);
}
