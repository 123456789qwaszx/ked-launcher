namespace Kl.Core;

public sealed record DialogueCheck(GameState Game, string Label, DialogueResult? Result = null,
    bool CanPreview = false, string? Line = null);

// 표시 확인은 현재의 Player·요청·작품·저장본에만 귀속한다. 거절은 닫은 뒤에도 배포를 막는다.
public sealed partial class LauncherSession
{
    public DialogueCheck InspectDialogue(DialogueDocument doc)
    {
        var root = doc.Project.Folder;
        var game = InspectGame(root);
        try
        {
            if (_state.Projects.FirstOrDefault() != root || !MatchesDialogue(root, doc.Binding, doc.Revision))
                return new(game, "작품 또는 저장본 변경 · 다시 열어 확인하세요");
            var rejected = Feedback(doc.Binding, doc.Revision) is { State: "rejected" } failure ? failure : null;
            // 거절된 설정도 같은 PNG를 복구한 뒤 홈에서 다시 요청할 수 있다. 배포 보류는 표시 회신이 해제한다.
            DialogueCheck Waiting(string label, DialogueResult? result = null, bool preview = false) =>
                rejected != null ? new(game, "저장본 거절", rejected, preview) : new(game, label, result, preview);

            if (doc.Data.Values.BrokenImage != null) return Waiting("그림 손상 · 표시 미확인");
            if (game == GameState.Closed) return Waiting("게임 종료 · 표시 미확인");
            if (game == GameState.Unknown) return Waiting("외부 게임 · 표시 미확인");
            if (_player.Channel is not { } channel || channel.Folder != root)
                return Waiting("연결 없음 · 표시 미확인");
            var state = channel.Read();
            if (!state.Connected) return Waiting("연결 종료 · 표시 미확인");
            if (game != GameState.Running) return Waiting("실행 대기 · 표시 미확인");
            if (state.Request.Binding != doc.Binding || state.Request.Story != doc.Binding.Story ||
                _state.SelectedStory(root) != doc.Binding.Story)
                return Waiting("실행한 이야기 확인 필요");
            if (state.Report is not { } report) return Waiting("응답 대기 · 표시 미확인");
            if (report.Mode == "error") return Waiting("재생 요청 거절 · 표시 미확인");
            var design = report.Design?.Digest == doc.Revision ? report.Design : null;
            if (report.Mode == "home")
                return Waiting("게임 홈 · 대화 표시 대기", design, doc.PreviewSupported);
            if (report.Line == null) return Waiting("대화 화면 대기", design);
            if (design == null) return Waiting("저장본 응답 대기 · 표시 미확인");
            if (design.State == "pending") return Waiting("대화 화면 적용 대기", design);
            if (design.State == "displayed" &&
                _results.TryGetValue((doc.Binding, doc.Revision), out var receipt) &&
                receipt.Request == state.Request.Id && receipt.Report == design)
                return new(game, "저장본 표시 확인", design, Line: report.Line);
            return Waiting("표시 미확인");
        }
        catch (Exception e) when (CastingError(e)) { return new(game, "표시 미확인 · " + e.Message); }
    }

    public GameAction CheckInGame(DialogueDocument doc)
    {
        GameAction Error(string message) => new(GameState.Closed, message);
        if (doc.Draft.Dirty) return Error("게임 구성을 먼저 저장하세요.");
        if (CheckDialogue(doc) is { } problem) return Error(problem);
        if (_state.SelectedStory(doc.Project.Folder) != doc.Binding.Story)
            return Error("템플릿에 지정된 이야기를 선택하세요.");
        return EnterGame();
    }

    // 사용자가 홈에서 선택할 때만 저장 없는 미리보기 요청을 보낸다. 진행 중인 대사를 건너뛰지 않는다.
    public PlayResult PreviewDialogue(DialogueDocument doc)
    {
        PlayResult Error(string message) => new(PlayOutcome.Failed, message);
        try
        {
            if (doc.Draft.Dirty) return Error("게임 구성을 먼저 저장하세요.");
            if (CheckDialogue(doc) is { } problem) return Error(problem);
            if (!InspectDialogue(doc).CanPreview || _player.Channel?.Read() is not { Report.Mode: "home" } home)
                return Error("이 작품의 게임 홈에서만 대사 미리보기를 열 수 있습니다.");
            var id = DistributionStory.DialogueExample(doc.Project.Folder, doc.Binding.Story);
            if (id == null) return Error("미리 볼 대사 줄이 없습니다. 게임에서 대화 화면을 열어 주세요.");
            var sent = SendLine(doc.Project.Folder, doc.Binding.Story, id, PlayerFeature.PreviewLine, null, home.Request.Id);
            if (sent.Ok) _player.ShowGame(doc.Project.Folder);
            return sent;
        }
        catch (Exception e) when (CastingError(e)) { return Error(e.Message); }
    }
}
