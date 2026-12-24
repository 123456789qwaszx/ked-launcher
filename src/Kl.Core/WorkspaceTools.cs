namespace Kl.Core;

public sealed partial class LauncherSession
{
    public bool Workspace { get; set; }

    // 도구 모음에 연결된 작품은 세션에서만 유지한다. 최근 목록을 읽을 때는 연결하지 않는다.
    public string? WorkspaceFolder { get; private set; }

    public bool TryAttachWorkspace(string folder)
    {
        if (WorkspaceFolder != null || Project()?.Project?.Folder != folder) return false;
        WorkspaceFolder = folder;
        return true;
    }

    public void DetachWorkspace() => WorkspaceFolder = null;
    public bool WorkspaceInUse(string folder) => Remote?.Root == folder || GameRunning(folder);
    public bool ActiveEditors => Remote?.Editors == true;
    public bool Saving => Remote?.Saving == true;

    internal bool Verified(PlayerReading? reading) => reading is { Line.Length: > 0, Revision: > 0 } &&
        reading == CurrentReading(true);

    public bool FollowPlayer
    {
        get => _state.FollowPlayer;
        set => _state.SetFollowPlayer(value);
    }
}
