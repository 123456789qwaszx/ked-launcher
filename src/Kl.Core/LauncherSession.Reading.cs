using System.Security.Cryptography;
using System.Text;

namespace Kl.Core;

public sealed record PlayerReading(string Request, string Story, string? Line, long Revision, long Edit,
    bool Preview, bool CanReplace, string Message);

public sealed partial class LauncherSession
{
    private bool _observe;
    private (string Request, long Revision, long At, bool Valid)? _checkedSource;
    public void ObservePlayer(bool enabled)
    {
        _observe = enabled;
        _player.ExclusivePreview = enabled;
        if (!enabled)
        {
            _player.StopReading();
            _samplePlayer.StopReading();
        }
    }

    private ReadingRequest? Track(ProjectView project, TargetPlayer target, string? story, string? line, string intent = "studioHome")
    {
        if (target.Binding == null && (!_observe || target.Status.Template is not
            { Id: PlayerTemplate.BuiltIn, Version: "0.6.0" or "0.7.0" })) return null;
        string? source = null;
        try { if (story != null) source = SourceVersion(project.Folder, story); }
        catch (Exception e) when (ContentError(e)) { /* 원본을 확인하지 못해도 일반 실행은 허용한다. */ }
        string id = Guid.NewGuid().ToString("N");
        return new(id, story, line, source, target.Binding, intent,
            target.Status.Package?.Manifest.Features.Contains("replaceText") == true,
            target.Binding is { } binding && target.Status.Package?.Dialogue != null
                ? report => ReportDialogue(project.Folder, binding, id, report) : null);
    }

    // 줄 요청과 원고·재생본의 기준을 묶되 파일 이름, 경로, 원고는 전송하지 않는다.
    private static string SourceVersion(string folder, string story)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var paths = DistributionStory.Walk(folder, "game/story")
            .Concat(DistributionStory.Walk(folder, "stories/" + story))
            .Append(KedProject.FileName).Append(SelectionFile);
        foreach (var relative in paths)
        {
            if (!relative.EndsWith(".yarn", StringComparison.OrdinalIgnoreCase) &&
                !relative.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) continue;
            string file = ContentUnit.Resolve(folder, relative);
            if (relative == SelectionFile && !File.Exists(file)) continue;
            using var input = File.OpenRead(file);
            hash.AppendData(Encoding.UTF8.GetBytes(relative + "\0"));
            hash.AppendData(SHA256.HashData(input));
        }
        return Convert.ToHexString(hash.GetHashAndReset());
    }

    private bool ConfirmSource(ProjectView project, ReadingRequest request, DisplayReport report, bool force)
    {
        if (!force && _checkedSource is { } cache && cache.Request == request.Id &&
            cache.Revision == report.Revision && Environment.TickCount64 - cache.At < 1000) return cache.Valid;
        bool valid = SourceMatches(project, request, report);
        _checkedSource = (request.Id, report.Revision, Environment.TickCount64, valid);
        return valid;
    }

    private static bool SourceMatches(ProjectView project, ReadingRequest request, DisplayReport report)
    {
        try
        {
            StorySync.CheckCurrent(project.Folder, request.Story!);
            return request.Source != null && request.Source == SourceVersion(project.Folder, request.Story!) &&
                    DistributionStory.HasUniqueLine(project, request.Story!, report.Line![5..]);
        }
        catch (Exception e) when (ContentError(e)) { return false; }
    }

    // 표시 갱신은 메모리만 읽는다. 파일과 줄은 명령 실행 때 다시 검증한다.
    public (string Label, bool Available) PositionLabel(GameState state)
    {
        if (state != GameState.Running)
            return (state switch
            {
                GameState.Starting => "게임 실행 요청 중",
                GameState.Unknown => "외부 게임 · 위치 미확인",
                _ => "게임 종료"
            }, false);
        if (_player.Channel is not { } channel || channel.Folder != _state.Projects.FirstOrDefault())
            return ("게임 실행 중 · 위치 미지원 · 스토리에서 직접 찾기", false);
        var current = channel.Read();
        if (!current.Connected)
            return ("게임 실행 중 · 위치 응답 없음 · 스토리에서 직접 찾기", false);
        var report = current.Report;
        if (current.Request.Binding != null)
        {
            if (report == null) return ("화면 표시 응답 대기 중", false);
            if (report.Mode == "home") return ("게임 홈 표시 확인", false);
            if (report.Mode == "stand") return ("인물 표시 확인", false);
            if (report.Mode == "error") return ("게임이 요청을 거절했습니다", false);
        }
        if (report?.Line == null || report.Mode is "idle" or "error" ||
            current.Request.Story is not { } story || _state.SelectedStory(channel.Folder) != story)
            return ("게임 실행 중 · 현재 대사 미확인", false);
        return ("게임 실행 중 · " + report.Line + EditStatus(current, report), true);
    }

    public PlayerReading? CurrentReading(bool verify = false)
    {
        if (_player.Channel is not { } channel || _state.Projects.FirstOrDefault() != channel.Folder) return null;
        var state = channel.Read();
        var request = state.Request;
        if (request.Story == null) return null;
        bool preview = request.Line != null;
        PlayerReading Unknown(string reason) => new(request.Id, request.Story, null, 0, 0, preview, false, reason);
        if (!_player.Alive(channel.Folder)) return Unknown("Player가 종료되었습니다");
        if (!state.Connected) return Unknown("Player 연결 종료 또는 응답 미지원");
        if (!PlayerLink.IsRunning(channel.Folder)) return Unknown("Player의 작품 잠금을 확인할 수 없습니다");
        if (state.Report == null) return Unknown("재생 요청을 보냈습니다 · 표시 위치 미확인");
        var report = state.Report;
        if (report.Mode is "idle" or "home" or "stand") return Unknown("현재 표시된 대사가 없습니다");
        if (report.Mode == "error") return Unknown("Player가 요청한 위치를 열지 못했습니다");
        if (_state.SelectedStory(channel.Folder) is { } selected && selected != request.Story)
            return Unknown("선택한 이야기와 재생 위치가 다릅니다");
        if (Project()?.Project is not { } project || !ConfirmSource(project, request, report, verify))
            return Unknown("원고·재생본 또는 줄 ID를 다시 확인하세요");
        string label = preview ? "줄 미리보기" : "현재 대사";
        return new(request.Id, request.Story, report.Line![5..], report.Revision, report.Edit,
            preview, report.Editable && (request.Binding == null || request.Replace) && !state.Pending, $"{label} · {report.Line[5..]}{EditStatus(state, report)}");
    }

    private static string EditStatus(ReadingState state, DisplayReport report) =>
        state.Pending ? " · 문구 확인 중" : report.Result switch
        {
            "applied" => " · 화면에만 반영됨 · 원고 미저장",
            "rejected" => " · 문구 반영 실패",
            _ => ""
        };

    public string? TryDisplayText(PlayerReading expected, string body)
    {
        if (string.IsNullOrWhiteSpace(body) || body.Length > 400 || body.Any(char.IsControl) ||
            body.IndexOfAny(['<', '>', '{', '}', '#', '\\']) >= 0)
            return "태그와 줄바꿈 없이 본문만 400자 이내로 입력하세요.";
        if (!expected.CanReplace || CurrentReading(true) != expected ||
            _player.Channel?.Queue(expected.Request, expected.Revision, expected.Edit, body) != true)
            return "표시 위치가 바뀌었거나 본문 교체를 지원하지 않습니다. 저장·합성 후 이 줄을 미리보세요.";
        return null;
    }
}
