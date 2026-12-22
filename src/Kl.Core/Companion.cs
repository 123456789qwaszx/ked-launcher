namespace Kl.Core;

public enum GameState { Closed, Starting, Running, Unknown }
public sealed record GameAction(GameState State, string Note);

public sealed partial class LauncherSession
{
    public IStartedProcess? OwnedGame(string folder) => _player.Owned(folder);

    public GameState InspectGame(string folder)
    {
        bool locked = PlayerLink.IsRunning(folder);
        return _player.Alive(folder) ? locked ? GameState.Running : GameState.Starting :
            locked ? GameState.Unknown : GameState.Closed;
    }

    // 자동 시작은 타이틀 전용이다. 실행 중인 외부 창에는 요청 파일을 보내지 않는다.
    public GameAction EnterGame(bool initial = false, string? returnTo = null)
    {
        GameAction Error(string reason) => new(GameState.Closed, reason);
        if (initial && OpenInitialSample()?.Problem is { } error) return Error(error);
        var read = Project();
        if (read?.Project is not { } project)
            return Error(read?.Problem ?? "게임 구성에서 견본이나 기존 작품을 여세요.");
        var root = project.Folder;
        // ‘게임으로’를 누른 사이 작품이 바뀌거나 창이 닫혀도 새 게임을 실행하지 않는다.
        if (returnTo != null && returnTo != root) return Error("현재 작품이 바뀌었습니다. 게임 구성을 확인하세요.");
        switch (InspectGame(root))
        {
            case GameState.Closed when returnTo != null: return Error("게임이 종료되었습니다. 게임 열기로 다시 시작하세요.");
            case GameState.Running: return new(GameState.Running, ShowGame(root));
            case GameState.Starting: return new(GameState.Starting, "실행 요청 중");
            case GameState.Unknown: return new(GameState.Unknown, "이미 열린 Player를 확인하세요. Alt+Tab으로 전환할 수 있습니다.");
        }
        var story = _state.SelectedStory(root);
        if (story == null && project.Stories.Count == 1 && SelectStory(root, project.Stories[0].Name))
            story = project.Stories[0].Name;
        if (story == null) return Error("게임 구성에서 재생할 이야기를 선택하세요.");
        var status = PlaybackStatus(project);
        if (status.Problem != null) return Error(status.Problem);
        if (status.Template == null && status.Package == null) return Error("게임 구성에서 검증된 Player를 작품에 연결하세요.");
        var result = StartGame(root, story);
        return result.Ok ? new(GameState.Starting, "실행 요청 중") : Error(result.Message);
    }
}
