using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace Kl.Core;

/// <summary>「재생」이 한 일.</summary>
public enum PlayOutcome
{
    /// <summary>켜져 있어 요청 파일을 썼다.</summary>
    Requested,

    /// <summary>꺼져 있어 켰다.</summary>
    Started,

    /// <summary>방금 켠 플레이어가 아직 잠금을 쥐지 않았다 — 아무것도 하지 않았다.</summary>
    Starting,

    /// <summary>플레이어가 깔려 있지 않고 자리도 모른다.</summary>
    NoPlayer,

    /// <summary>요청 파일을 쓰지 못했거나 켜지 못했다.</summary>
    Failed,
}

/// <param name="Message">알림 줄에 그대로 보일 글.</param>
public sealed record PlayResult(PlayOutcome Outcome, string Message)
{
    /// <summary>플레이어가 그 이야기로 간다 — 보냈거나 켰다.</summary>
    public bool Ok => Outcome is PlayOutcome.Requested or PlayOutcome.Started;
}

/// <summary>
/// <b>「재생」의 차례</b>(docs/SPEC.md §8.4 · 런타임 docs/PLAN_player.md §5.3 · §5.5) — 프로젝트의 이야기를 플레이어에서 처음부터 튼다.
///
///   ① 잠금(<c>&lt;프로젝트&gt;/player.lock</c>)을 본다 — 플레이어가 도는 동안 쥐고 있다
///   ② 켜져 있으면 요청 파일(<c>&lt;프로젝트&gt;/player-request.json</c>)을 한 번에 바꿔 쓴다 — 플레이어는 고친 시각으로 알아챈다
///   ③ 꺼져 있으면 <c>--project &lt;절대 경로&gt; --story &lt;이야기&gt;</c>로 켠다
///   ④ 플레이어가 없으면 알린다 — 조용히 넘기지 않는다
///
/// <b>켜지는 중</b>: 플레이어는 켜지고 조금 뒤에야 잠금을 쥔다. 그 사이에 또 켜면 둘째가 "이미 켜져 있다"만 띄우고 남고, 켤 때 이미
/// 있던 요청 파일은 플레이어가 따르지 않는다. 그래서 방금 켠 것이 아직 살아 있으면 아무것도 하지 않고 알린다.
///
/// <b>이 차례는 세 곳에 따로 있다</b> — ked-story-tools(<c>St.Authoring/Playing/PlayerLink</c>) · ked-story-director
/// (<c>Vn.Authoring/Playing/PlayerLink</c>) · 여기. 저장소가 달라 코드를 나누지 못한다. 플레이어의 약속(파일의 이름 · 자리 · 내용)이
/// 바뀌면 셋을 함께 고친다. Studio는 이야기 시작, 저장 없는 줄 미리보기, 인물 확인만 보낸다.
/// </summary>
public sealed class PlayerLink(IProcessStarter starter)
{
    /// <summary>켜져 있음의 표시 — 플레이어가 도는 동안 쥔다.</summary>
    public const string LockFileName = "player.lock";

    /// <summary>플레이어에게 보내는 요청.</summary>
    public const string RequestFileName = "player-request.json";

    private static readonly JsonSerializerOptions Json = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
    };
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

    // 마지막으로 켠 플레이어와 그 프로젝트 — 켜지는 중인지 안다.
    private static readonly StringComparer Paths = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
    private readonly Dictionary<string, (IStartedProcess Process, string Exe)> _started = new(Paths);

    internal bool ExclusivePreview { get; set; }
    private readonly Dictionary<string, string> _preview = new(Paths);

    private bool Starting(string project)
    {
        if (!_started.TryGetValue(project, out var entry)) return false;
        if (!entry.Process.HasExited) return true;
        if (Channel?.Folder == project) StopReading();
        _started.Remove(project);
        _preview.Remove(project);
        return false;
    }

    internal bool Uses(string folder) => _started.Values.Any(e => !e.Process.HasExited &&
        e.Exe.StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase));

    internal bool Busy(string project) => Starting(Path.GetFullPath(project)) || IsRunning(project);

    /// <summary>
    /// 그 프로젝트의 플레이어가 켜져 있는가 — 잠금 파일을 누가 쥐고 있는가. 있는 파일을 쓰기로 열어 보고 곧바로 닫는다:
    /// 열리지 않으면 켜져 있다. 파일이 남아 있는 것만으로는 켜져 있는 것이 아니다. 파일을 만들지 않는다.
    /// </summary>
    public static bool IsRunning(string project)
    {
        string path = Path.Combine(project, LockFileName);

        if (!File.Exists(path))
        {
            return false;
        }

        try
        {
            using FileStream probe = new(path, FileMode.Open, FileAccess.Write, FileShare.ReadWrite);
            return false;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return true;
        }
    }

    /// <summary>그 이야기(<c>game/story/&lt;이야기&gt;</c>)의 첫 챕터를 처음부터 튼다.</summary>
    /// <param name="executable">플레이어의 실행 파일 — 모르면 <c>null</c>(켜져 있으면 그래도 보낸다).</param>
    public PlayResult PlayStory(string project, string story, string? executable, bool pinned = false)
        => Deliver(project, executable, ["--story", story], new { story }, story + "의 처음부터 튼다", pinned);

    internal ReadingChannel? Channel { get; private set; }

    private string? _lastRequest;

    internal void StopReading()
    {
        if (Channel != null && _lastRequest != null)
        {
            try
            {
                string file = ContentUnit.Resolve(Channel.Folder, RequestFileName);
                if (new FileInfo(file) is { Exists: true, Length: <= 8192 } && File.ReadAllText(file) == _lastRequest)
                    File.Delete(file);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException) { }
        }
        _lastRequest = null;
        Channel?.Dispose();
        Channel = null;
    }

    internal IStartedProcess? Owned(string project) => Starting(project) ? _started[project].Process : null;
    internal bool Alive(string project) => Starting(project);

    internal PlayResult StudioStory(string project, string story, string executable, ReadingRequest? reading)
        => Deliver(project, executable, ["--story", story], new { story }, story + "의 처음부터 튼다", true, reading: reading);

    internal PlayResult GoToLine(string project, string line, string executable, ReadingRequest? reading)
        => Deliver(project, executable, ["--line", line], new { line }, "줄 이동", true, reading: reading);

    internal PlayResult Seek(string project, string line, long atUs, string executable, ReadingRequest? reading)
        => Deliver(project, executable, ["--preview-line", line, "--at-us", atUs.ToString(System.Globalization.CultureInfo.InvariantCulture)],
            new { previewLine = line, atUs }, "시간 미리보기", true, reading: reading);

    internal PlayResult PreviewLine(string project, string line, string executable, ReadingRequest? reading = null)
        => Deliver(project, executable, ["--preview-line", line], new { previewLine = line }, $"줄 미리보기 · {line}", true, reading: reading);

    internal PlayResult ShowStand(string project, StandTarget target, string executable, DateTime? expected, ReadingRequest? reading = null)
    {
        var (character, outfit, expression, background, companion) = target;
        string figure = expression != null ? $"{character}:{outfit}:{expression}" :
            outfit != null ? $"{character}:{outfit}" : character;
        List<string> args = ["--stand", figure];
        if (background != null) args.AddRange(["--background", background]);
        if (companion != null) args.AddRange(["--beside", companion]);
        var beside = companion == null ? null : new { character = companion };
        return Deliver(project, executable, args, new { stand = new { character, outfit, expression, background, beside } },
            $"인물 확인 · {character}", true, expected, reading);
    }

    private PlayResult Deliver(string project, string? executable, IReadOnlyList<string> args, object request,
        string message, bool pinned, DateTime? expected = null, ReadingRequest? reading = null)
    {
        project = Path.GetFullPath(project);

        string? owner = args[0] is "--stand" or "--preview-line" ? args[0] : null;
        if (IsRunning(project))
        {
            if (pinned && (!Starting(project) || !Paths.Equals(_started[project].Exe, executable)))
                return new PlayResult(PlayOutcome.Failed, "실행 중인 Player를 확인할 수 없습니다. 닫은 뒤 다시 재생하세요.");
            if (ExclusivePreview && owner != null && _preview.TryGetValue(project, out var previous) && previous != owner)
                return new(PlayOutcome.Failed, "인물 확인과 줄 미리보기를 전환하려면 이전 Player를 닫고 다시 요청하세요.");
            try
            {
                string path = Path.Combine(project, RequestFileName);
                string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                try
                {
                    var payload = JsonSerializer.SerializeToNode(request, Json)!;
                    var channel = Channel?.Folder == project ? Channel : null;
                    if (reading?.Binding != null)
                    {
                        if (channel?.Read() is not { Connected: true, Report: not null } current || current.Request.Binding != reading.Binding)
                            return new(PlayOutcome.Failed, "게임의 표시 응답과 작품을 확인하세요. 연결이 끊겼으면 게임을 닫고 다시 여세요.");
                        payload["kedLaunch"] = reading.Intent;
                    }
                    if (reading != null && channel != null) payload["studioRequest"] = reading.Id;
                    string body = payload.ToJsonString(Json) + "\n";
                    File.WriteAllText(temp, body, Utf8);
                    if (expected.HasValue && File.GetLastWriteTimeUtc(path) != expected)
                        return new(PlayOutcome.Failed, "다른 요청이 있어 실시간 연결을 중단했습니다.");
                    if (pinned && (!Starting(project) || !IsRunning(project)))
                        return new(PlayOutcome.Failed, "실행 중인 Player가 종료되었습니다.");
                    if (reading?.FromHome != null)
                    {
                        if (channel?.PublishFromHome(reading, () => File.Move(temp, path, overwrite: true)) != true)
                            return new(PlayOutcome.Failed, "게임 홈을 떠나 미리보기를 취소했습니다.");
                    }
                    else
                    {
                        File.Move(temp, path, overwrite: true);
                        if (reading != null) channel?.Begin(reading);
                        else if (channel != null) StopReading();
                    }
                    if (reading?.Binding != null) _lastRequest = body;
                    if (owner != null) _preview[project] = owner;
                }
                finally { File.Delete(temp); }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                return new PlayResult(PlayOutcome.Failed, $"플레이어에 보내지 못했다 — {exception.Message}");
            }

            return new PlayResult(PlayOutcome.Requested, reading == null ? $"플레이어에 보냈다 — {message}" : "재생 요청을 보냈습니다.");
        }

        if (expected.HasValue || reading?.FromHome != null) return new(PlayOutcome.Failed, "Player 연결이 종료되었습니다.");
        if (Starting(project))
        {
            return new PlayResult(
                PlayOutcome.Starting,
                "플레이어가 켜지는 중이다 — 잠시 뒤에 다시 누른다(계속 이러면 플레이어 창의 알림을 본다)");
        }

        if (executable is null)
        {
            return new PlayResult(PlayOutcome.NoPlayer, "플레이어가 설치되지 않았습니다. 도구 관리에서 Player를 설치하세요.");
        }

        return Launch(project, executable, args, owner, message, reading);
    }

    internal bool ShowGame(string project) => Starting(project) && _started[project].Process.ShowWindow();

    internal PlayResult Title(string project, string executable, ReadingRequest? reading)
    {
        if (Busy(project)) return new(PlayOutcome.Failed, "이미 열린 게임 창을 확인하세요.");
        return Launch(project, executable, [], null, "게임 창에서 시작하세요.", reading);
    }

    private PlayResult Launch(string project, string executable, IReadOnlyList<string> args, string? owner,
        string message, ReadingRequest? reading)
    {
        StopReading();
        if (reading != null)
        {
            try { Channel = new ReadingChannel(project, reading); }
            catch (System.Net.Sockets.SocketException)
            {
                if (reading.Binding != null) return new(PlayOutcome.Failed, "게임 응답 연결을 열 수 없습니다.");
            }
            if (reading.Binding is { } b)
                args = [.. b.LaunchArguments(reading.Intent!), .. args];
        }
        StartResult started = starter.StartStudioPlayer(
            executable,
            Path.GetDirectoryName(executable) ?? string.Empty,
            ["--project", project, .. args], Channel?.Ticket);
        if (started.Process == null || !started.Ok) StopReading();
        if (reading?.Binding != null && started.Process == null && started.Ok)
            return new(PlayOutcome.Failed, "시작한 게임 프로세스를 확인할 수 없습니다.");

        if (started.Problem is { } problem)
        {
            return new PlayResult(PlayOutcome.Failed, $"플레이어를 켜지 못했다 — {problem}");
        }

        if (started.Process != null)
        {
            Channel?.Attach(started.Process);
            _started[project] = (started.Process, executable);
            if (owner != null) _preview[project] = owner;
        }
        return new PlayResult(PlayOutcome.Started, reading == null ? $"플레이어를 켰다 — {message}" : "재생 요청을 보냈습니다.");
    }
}
