using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Kl.Core;

// 프로세스마다 임의의 세션을 하나 발급한다. 공유 요청 파일에는 요청 ID만 남긴다.
internal sealed record ReadingRequest(string Id, string? Story, string? Line, string? Source,
    TemplateBinding? Binding = null, string? Intent = null, bool Replace = false, Action<DialogueResult>? OnDialogue = null,
    string? FromHome = null);
internal sealed record DisplayReport(int V, string Session, string Project, string? Request, long Revision,
    string? Story, string? Line, string Mode, bool Editable, long Edit, string? Result, int? Pid = null, SceneFrame? Scene = null,
    DialogueResult? Design = null);
internal sealed record ReadingState(ReadingRequest Request, DisplayReport? Report, bool Pending, bool Connected);

// Studio가 연 한 Player만 응답할 수 있다. 화면 조작과 게임 구성 확인 기록을 분리한다.
internal sealed class ReadingChannel : IDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource _stop = new();
    private readonly Lock _gate = new();
    private readonly string _session = Guid.NewGuid().ToString("N");
    private readonly string _project;
    private ReadingRequest _request;
    private DisplayReport? _latest;
    private IStartedProcess? _process;
    internal void Attach(IStartedProcess process)
    {
        lock (_gate) _process = process;
    }
    private long _received;
    private string? _queued;
    private bool _pending, _ended;
    private static readonly JsonSerializerOptions Json = new(PlayerTemplate.Json) { WriteIndented = false };

    internal string Folder { get; }
    internal string Ticket { get; }

    internal ReadingChannel(string folder, ReadingRequest request)
    {
        Folder = folder;
        _request = request;
        string path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        if (OperatingSystem.IsWindows()) path = path.ToUpperInvariant();
        _project = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(path)));
        _listener.Start(1);
        Ticket = $"{((IPEndPoint)_listener.LocalEndpoint).Port}:{_session}:{request.Id}";
        _ = Listen(_stop.Token);
    }

    internal void Begin(ReadingRequest request)
    {
        lock (_gate)
        {
            _request = request;
            _latest = null;
            _queued = null;
            _pending = false;
        }
    }

    // 홈을 떠난 사이의 재생 요청을 차단하고 파일 게시와 요청 전환 사이에 도착한 보고를 놓치지 않는다.
    internal bool PublishFromHome(ReadingRequest next, Action publish)
    {
        lock (_gate)
        {
            if (!Fresh || _latest?.Mode != "home" || _request.Id != next.FromHome ||
                _request.Binding != next.Binding || _process is not { HasExited: false }) return false;
            publish();
            Begin(next);
            return true;
        }
    }

    private bool Fresh => !_ended && _latest != null && Environment.TickCount64 - _received < 2500;

    internal ReadingState Read()
    {
        lock (_gate) return new(_request, Fresh ? _latest : null, _pending, !_ended);
    }

    internal bool Queue(string request, long revision, long edit, string body)
    {
        lock (_gate)
        {
            if (_request.Binding != null && !_request.Replace) return false;
            if (!Fresh || _pending || _latest is not { Editable: true, Mode: "play" or "preview" } report ||
                _request.Id != request || report.Revision != revision || report.Edit != edit) return false;
            _queued = body;
            _pending = true;
            return true;
        }
    }

    // 줄을 다시 만나도 표시 번호가 다르다. 지난 줄·요청·편집의 응답으로 최신 상태를 되감지 않는다.
    internal object Receive(DisplayReport r)
    {
        lock (_gate)
        {
            bool package = _request.Binding != null;
            if (package && (_process == null || _process.HasExited || _process.Id <= 0 || r.Pid != _process.Id))
                return new { };
            if (_ended || r.V != (package ? 2 : 1) || r.Session != _session || r.Project != _project ||
                r.Request != _request.Id || r.Revision < 1 || r.Edit < 0 ||
                r.Mode is not ("idle" or "error" or "play" or "preview") &&
                !(package && (r.Mode == "home" && _request.Intent == "studioHome" ||
                    r.Mode == "stand" && _request.Intent == "stand"))) return new { };
            if (r.Mode is "play" or "preview")
            {
                if (_request.Intent == "stand" || _request.Story == null || r.Story != _request.Story || r.Line is not { Length: > 5 and <= 512 } ||
                    !r.Line.StartsWith("line:", StringComparison.Ordinal) || r.Line.Any(char.IsControl) ||
                    (_request.Line == null ? r.Mode != "play" : r.Mode != "preview" || r.Line != _request.Line))
                    return new { };
            }
            else if (r.Line != null || r.Story != null || r.Editable) return new { };

            if (r.Scene is { } scene && (!package || r.Line == null || !scene.Valid())) return new { };
            if (r.Design is { } design && (_request.OnDialogue == null || !design.Valid() ||
                design.State == "displayed" && r.Line == null)) return new { };
            if (_latest is { } old && r.Revision <= old.Revision)
            {
                if (r.Revision < old.Revision) return new { };
                if (r.Scene != null && old.Scene != null && r.Scene.Sequence < old.Scene.Sequence) return new { };
                var previous = old with { Scene = r.Scene, Design = r.Design };
                if (r != previous)
                {
                    if (!_pending || _queued != null || r.Edit != old.Edit + 1 || r.Result is not ("applied" or "rejected")
                        || r != (previous with { Edit = r.Edit, Result = r.Result })) return new { };
                    _pending = false;
                }
            }
            else
            {
                if (r.Edit != 0 || r.Result != null) return new { };
                _queued = null;
                _pending = false;
            }
            if (_queued != null && !Fresh)
            {
                _queued = null;
                _pending = false;
            }
            if (r.Design != null) _request.OnDialogue?.Invoke(r.Design);
            _latest = r;
            _received = Environment.TickCount64;
            if (_queued == null) return new { };
            string body = _queued;
            _queued = null;
            return new { r.Session, r.Project, r.Request, r.Story, r.Line, r.Mode, r.Revision, edit = r.Edit + 1, text = body };
        }
    }

    private async Task Listen(CancellationToken stop)
    {
        try
        {
            // 구판은 연결하지 않으므로 대기 소켓도 닫는다.
            _stop.CancelAfter(TimeSpan.FromSeconds(45));
            using var client = await _listener.AcceptTcpClientAsync(stop).ConfigureAwait(false);
            _listener.Stop();
            client.NoDelay = true;
            using var stream = client.GetStream();
            var size = new byte[2];
            while (true)
            {
                _stop.CancelAfter(TimeSpan.FromSeconds(15));
                await stream.ReadExactlyAsync(size, stop).ConfigureAwait(false);
                int count = BinaryPrimitives.ReadUInt16BigEndian(size);
                if (count is < 1 or > 32768) break;
                var data = new byte[count];
                await stream.ReadExactlyAsync(data, stop).ConfigureAwait(false);
                var report = JsonSerializer.Deserialize<DisplayReport>(data, Json);
                if (report == null) break;
                var reply = JsonSerializer.SerializeToUtf8Bytes(Receive(report), Json);
                if (reply.Length > 4096) break;
                BinaryPrimitives.WriteUInt16BigEndian(size, (ushort)reply.Length);
                await stream.WriteAsync(size, stop).ConfigureAwait(false);
                await stream.WriteAsync(reply, stop).ConfigureAwait(false);
            }
        }
        catch (Exception e) when (e is IOException or SocketException or JsonException or
                                   OperationCanceledException or ObjectDisposedException or InvalidOperationException)
        {
            // 확인 기능이 끊겨도 Player는 계속 재생한다.
        }
        finally
        {
            _listener.Stop();
            lock (_gate)
            {
                _ended = true;
                _queued = null;
                _stop.Dispose();
            }
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_ended) return;
            _ended = true;
            _queued = null;
            _stop.Cancel();
        }
    }
}
