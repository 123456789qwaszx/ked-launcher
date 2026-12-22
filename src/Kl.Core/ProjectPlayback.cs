namespace Kl.Core;

public enum PlayerFeature { Story, Stand, PreviewLine, Line, Seek }
public enum FeatureSupport { Unknown, Unsupported, Supported }

// 제품 버전이나 작품 파일에서 외부 실행본의 편집 기능을 추정하지 않는다.
public sealed record PlayerStatus(PlayerTemplate? Template, string Label, string? Problem)
{
    public InstalledTemplate? Package { get; init; }

    public FeatureSupport Support(PlayerFeature feature)
    {
        if (Package is { } package)
            return package.Manifest.Features.Contains(feature switch
            {
                PlayerFeature.Story => "story", PlayerFeature.PreviewLine => "previewLine",
                PlayerFeature.Stand => "stand", PlayerFeature.Seek => "seek", _ => "line"
            }) ? FeatureSupport.Supported : FeatureSupport.Unsupported;
        if (feature == PlayerFeature.Story) return FeatureSupport.Supported;
        if (Template is not { Id: PlayerTemplate.BuiltIn } player) return FeatureSupport.Unknown;
        return (player.Version, feature) switch
        {
            ("0.6.0" or "0.7.0", PlayerFeature.Stand or PlayerFeature.PreviewLine) => FeatureSupport.Supported,
            ("0.5.0" or "0.5.1", PlayerFeature.Stand) => FeatureSupport.Supported,
            ("0.1.0" or "0.2.0" or "0.3.0" or "0.5.0" or "0.5.1", _) => FeatureSupport.Unsupported,
            _ => FeatureSupport.Unknown
        };
    }

    // 작품 홈은 열 수 있어도 이야기 직행은 지원하지 않을 수 있다.
    public string? StoryStartProblem(string story, string? selected) =>
        Unavailable(PlayerFeature.Story) ??
        (Package != null && (story != Package.Manifest.Story || story != selected)
            ? "템플릿에 고정한 이야기를 선택하세요." : null);

    public string? Unavailable(PlayerFeature feature)
    {
        if (Problem != null) return Problem;
        var name = feature switch
        {
            PlayerFeature.Stand => "인물 확인", PlayerFeature.Story => "이야기 직접 시작",
            PlayerFeature.Line => "일반 줄 이동", PlayerFeature.Seek => "시간 미리보기", _ => "저장 없는 줄 미리보기"
        };
        return Support(feature) switch
        {
            FeatureSupport.Supported => null,
            FeatureSupport.Unsupported when Package != null => $"{Label} · {name} 미지원. 게임 홈에서 확인하세요.",
            FeatureSupport.Unsupported => $"{Label}은 {name}를 지원하지 않습니다. Player 템플릿을 변경하세요.",
            _ => $"{Label}의 {name} 지원을 확인하지 못했습니다. 일반 재생은 작업대에서 직접 선택하세요."
        };
    }
}

public sealed record StandTarget(string Character, string? Outfit, string? Expression, string? Background, string? Beside);

public sealed partial class LauncherSession
{
    // 경로를 호스트 밖으로 내보내지 않는다. 표시 시에는 지문 계산을 생략하고 실행·배포 시 다시 확인한다.
    private sealed record TargetPlayer(PlayerStatus Status, string? Executable, bool Missing = false, string? Revision = null, TemplateBinding? Binding = null);
    private TargetPlayer TargetOf(ProjectView project, bool verify)
    {
        var choice = SelectionOf(project, verify, out string? executable);
        if (choice.Package is { } package)
            return new(new(null, package.Label, null) { Package = package }, executable, Revision: choice.Revision, Binding: choice.Binding);
        if (choice.Template != null || choice.Problem != null)
            return new(new(choice.Template, choice.Template?.Label ?? "Player 선택 오류", choice.Problem), executable, Revision: choice.Revision);
        return DefaultTarget(project) with { Revision = choice.Revision };
    }

    private TargetPlayer DefaultTarget(ProjectView project)
    {
        if (InstalledPlayer is { } version)
        {
            var template = PlayerTemplate.Standard(version);
            var label = $"플레이어 {version}";
            try { return new(new(template, label, null), ResolvePlayer(template, project.Player, true)); }
            catch (Exception e) when (ContentError(e)) { return new(new(template, label, e.Message), null); }
        }
        // 기존 PC 등록은 일반 실행만 허용한다. 배포에는 명세가 필요하다.
        if (_locations?.Read(PlayerLocationName) is { } path)
            return new(new(null, "외부 플레이어", null), path);
        return new(new(null, "Player 미설치", "플레이어가 설치되지 않았습니다. 도구 관리에서 Player를 설치하거나 이 작품의 Player를 연결하세요."), null, Missing: true);
    }

    // 작업대에서 공용 판을 바꾸거나 사용 중인 설치본을 지울 때도 현재 작품의 잠금을 존중한다.
    private string? PlayerChangeProblem(string tool, ToolVersion? removing = null)
    {
        if (tool != PlayerTool || Project()?.Project is not { } project || !_player.Busy(project.Folder)) return null;
        var selected = SelectedPlayer(project);
        if (selected.Binding != null) return null;
        if (removing == null && selected.Template != null) return null;
        if (removing != null && (selected.Template != null
            ? selected.Template != PlayerTemplate.Standard(removing.Value)
            : InstalledPlayer != removing)) return null;
        return "실행 중인 Player를 닫고 다시 변경하세요.";
    }

    public PlayerStatus PlaybackStatus(ProjectView project) => TargetOf(project, false).Status;

    private static PlayResult Blocked(TargetPlayer target, string error) =>
        new(target.Missing ? PlayOutcome.NoPlayer : PlayOutcome.Failed, error);

    public bool GameRunning(string folder) => _player.Busy(folder);

    // 창 보기는 실행 및 요청 파일 쓰기와 분리한다. 프로세스가 끝나도 새로 시작하지 않는다.
    public string ShowGame(string folder) =>
        _state.Projects.FirstOrDefault() == folder && _player.ShowGame(folder)
            ? "게임 창으로 이동했습니다."
            : "게임 창을 열 수 없습니다. 실행 중이면 작업 표시줄이나 Alt+Tab으로 전환하세요.";

    public PlayResult StartGame(string folder, string story)
    {
        if (Project()?.Project is not { } project || project.Folder != folder ||
            _state.SelectedStory(folder) != story || !project.Stories.Any(s => s.Name == story && s.HasGame))
            return new(PlayOutcome.Failed, "작품과 재생할 이야기를 다시 확인하세요.");
        var target = TargetOf(project, true);
        if (target.Status.Problem is { } error) return Blocked(target, error);
        try
        {
            StorySync.CheckCurrent(folder, story);
            if (target.Status.Package is { } package)
            {
                if (story != package.Manifest.Story) return Blocked(target, "템플릿에 고정한 이야기를 선택하세요.");
                var data = new DistributionStory(folder, story);
                data.Inspect(false);
                TemplateContent.Extra(folder, package, data);
            }
        }
        catch (Exception e) when (CastingError(e)) { return new(PlayOutcome.Failed, e.Message); }
        var result = _player.Title(folder, target.Executable!, Track(project, target, story, null));
        if (!result.Ok) return result;
        _state.RecordUse(folder, Now);
        return result with { Message = target.Binding != null ? "게임 홈을 요청했습니다." :
            "별도 게임 창에서 시작하세요. 스토리 탭으로 바로 이동할 수도 있습니다." };
    }

    public PlayResult PreviewLine(string folder, string story, string id, long? atUs = null) =>
        SendLine(folder, story, id, atUs == null ? PlayerFeature.PreviewLine : PlayerFeature.Seek, atUs);

    public PlayResult GoToLine(string folder, string story, string id) =>
        SendLine(folder, story, id, PlayerFeature.Line, null);

    private PlayResult SendLine(string folder, string story, string id, PlayerFeature feature, long? atUs, string? homeRequest = null)
    {
        if (Project()?.Project is not { } project || project.Folder != folder ||
            !project.Stories.Any(s => s.Name == story && s.HasGame))
            return new(PlayOutcome.Failed, "작품과 이야기의 재생 데이터를 다시 확인하세요.");
        var target = TargetOf(project, true);
        if (atUs < 0 || target.Binding is { } binding && (binding.Story != story || _state.SelectedStory(folder) != story))
            return Blocked(target, "선택한 이야기와 미리보기 시간을 확인하세요.");
        if (target.Status.Unavailable(feature) is { } reason) return Blocked(target, reason);
        try
        {
            StorySync.CheckCurrent(folder, story);
            string raw = id.StartsWith("line:", StringComparison.Ordinal) ? id[5..] : id;
            if (string.IsNullOrWhiteSpace(raw) || !DistributionStory.HasUniqueLine(project, story, raw))
                return new(PlayOutcome.Failed, "선택한 줄을 재생본에서 한 곳으로 확인할 수 없습니다. 대본 합성 상태를 확인하세요.");
            string line = "line:" + raw;
            if (feature == PlayerFeature.Line)
                return _player.GoToLine(folder, line, target.Executable!, Track(project, target, story, null, "line"));
            if (atUs is { } time)
                return _player.Seek(folder, line, time, target.Executable!, Track(project, target, story, line, "seek"));
            var request = Track(project, target, story, line, "previewLine");
            if (homeRequest != null)
            {
                if (request?.Binding == null) return Blocked(target, "작품의 게임을 다시 확인하세요.");
                request = request with { FromHome = homeRequest };
            }
            return _player.PreviewLine(folder, line, target.Executable!, request);
        }
        catch (Exception e) when (ContentError(e)) { return new(PlayOutcome.Failed, e.Message); }
    }

    public PlayResult ShowStand(string folder, StandTarget figure, DateTime? expected = null)
    {
        if (Project()?.Project is not { } project || project.Folder != folder)
            return new(PlayOutcome.Failed, "현재 작품이 바뀌었습니다.");
        var target = TargetOf(project, true);
        if (target.Status.Unavailable(PlayerFeature.Stand) is { } reason) return Blocked(target, reason);
        return _player.ShowStand(project.Folder, figure, target.Executable!, expected,
            Track(project, target, null, null, "stand"));
    }
}
