using Ked.Workspace;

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
    private sealed record EditorWindow(string Folder, string? Story, string Path, IStartedProcess Process, WorkspaceWire Wire)
    {
        public (string Request, long Revision)? Followed;
        public bool Unsupported;
        public int Retries;
    }
    private readonly Dictionary<string, EditorWindow> _editors = [];

    public IStartedProcess? OwnedEditor(string role)
    {
        if (!_editors.TryGetValue(role, out var editor)) return null;
        if (editor.Process.HasExited)
        {
            _editors.Remove(role);
            if (role == ToolsFile.StagerRole) _stagerStop?.Cancel();
            return null;
        }
        return _state.Projects.FirstOrDefault() == editor.Folder &&
            (role == ToolsFile.AssetsRole || _state.SelectedStory(editor.Folder) == editor.Story) ? editor.Process : null;
    }

    private RunResult LaunchEditor(WorkbenchView bench, WorkbenchTool button, string path, PlayerReading? location = null)
    {
        string role = button.Role;
        if (Saving) return new(false, "저장·합성을 마친 뒤 여세요.");
        if (OwnedEditor(role) is { } process && _editors[role].Path == path)
            return process.ShowWindow() ? new(true) : new(false, "이미 연 도구입니다. Alt+Tab으로 전환하세요.");
        if (_editors.ContainsKey(role)) return new(false, "다른 작품이나 원고가 열려 있습니다. 입력을 저장하고 먼저 닫아 주세요.");
        var picked = ToolCard.Pick(_installed.List(button.Tool), _state.Picked(button.Tool));
        if (picked == null) return new(false, "설정 → 도구 관리에서 설치 상태를 확인하세요.");
        if (ToolRunner.Executable(picked, out var error) is not { } exe) return new(false, error);
        var presence = _starter.InspectEditor(exe, out var ids);
        if (presence != EditorPresence.None)
        {
            string action = role switch
            {
                ToolsFile.WriterRole => "스토리",
                ToolsFile.StagerRole => "연출",
                _ => button.Label
            };
            string file = Path.GetFileName(exe);
            string processes = $"{file} {ids.Length}개 (PID {string.Join(", ", ids.Take(4))}{(ids.Length > 4 ? " 외" : "")})";
            return new(false, presence switch
            {
                EditorPresence.Window => $"{button.Title} 창이 이미 열려 있습니다. 이 Studio에서 연 창인지 확인할 수 없습니다.\nAlt+Tab으로 {button.Title} 창을 찾아 저장하고 닫은 뒤 ‘{action}’ 버튼을 다시 누르세요.",
                EditorPresence.ProcessOnly => $"{button.Title} 창을 찾지 못해 중복 실행을 보류했습니다.\n작업 관리자(Ctrl+Shift+Esc) → 세부 정보에서 확인하세요. {processes}\n기존 작업을 저장하고 편집기가 종료되면 ‘{action}’ 버튼을 다시 누르세요.",
                _ => $"{button.Title} 실행 여부를 조회하지 못했습니다.\n잠시 후 ‘{action}’ 버튼을 다시 누르세요. 계속되면 작업 관리자에서 {file} 항목을 확인하세요."
            });
        }
        if (!Directory.Exists(path) && !File.Exists(path)) return new(false, "대상 파일을 다시 확인하세요.");
        var sync = role == ToolsFile.WriterRole && bench.Current != null ?
            new StorySync(bench.Project.Folder, bench.Current.Name) : null;
        string session = WorkspaceWire.NewId();
        if (location != null && (role != ToolsFile.StagerRole || !Verified(location))) return new(false, "대사 위치가 바뀌었습니다.");
        string[] arguments = location == null ? [path] : [path, "--line", location.Line!];
        var result = _starter.StartEditor(exe, picked.Directory, arguments, session);
        if (result.Process == null || !result.Ok) return new(false, result.Problem ?? "도구를 실행할 수 없습니다.");
        _editors[role] = new(bench.Project.Folder, bench.Current?.Name, path, result.Process, new WorkspaceWire(session, role, path));
        if (sync != null) ListenForSave(session,_editors[role],sync);
        if (role == ToolsFile.StagerRole) ListenForStagePreview(session, _editors[role]);
        return new(true);
    }

    private CancellationTokenSource? _stagerStop;

    // 연출 F6도 런처가 Player 요청 번호를 발급한다. 연출 창은 줄 ID만 보낸다.
    private void ListenForStagePreview(string session, EditorWindow editor)
    {
        _stagerStop?.Cancel();
        var stop = _stagerStop = new();
        var context = SynchronizationContext.Current;
        var port = new WorkspaceWire(session + "-play", "stagePreview", editor.Path);
        long last = 0;
        _ = port.Serve(["preview"], call =>
        {
            var result = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            void Run(object? _)
            {
                try
                {
                    if (stop.IsCancellationRequested || !Workspace || !_observe || Saving ||
                        call.Value is not { Length: > 0 } line || editor.Story == null ||
                        call.Revision <= last || Environment.TickCount64 >= call.Deadline ||
                        OwnedEditor(ToolsFile.StagerRole) != editor.Process)
                    {
                        result.SetResult("rejected");
                        return;
                    }
                    last = call.Revision;
                    if (InspectGame(editor.Folder) is GameState.Unknown or GameState.Starting)
                    {
                        result.SetResult("unavailable");
                        return;
                    }
                    var play = PreviewLine(editor.Folder, editor.Story, line);
                    result.SetResult(play.Ok ? "sent" : "failed");
                    if (!play.Ok) SaveStatus?.Invoke(play.Message);
                }
                catch (Exception e) when (ContentError(e) || e is InvalidOperationException)
                {
                    result.TrySetResult("failed");
                }
            }
            if (context == null) Run(null); else context.Post(Run, null);
            return result.Task;
        }, stop.Token);
    }

    public bool WorkspaceInUse(string folder) => Remote?.Root == folder || Saving || ActiveEditors || GameRunning(folder);

    public bool ActiveEditors => _editors.Values.Any(e => !e.Process.HasExited);

    public async Task<string> ContactEditor(string role, string command, PlayerReading? reading = null)
    {
        if (OwnedEditor(role) is not { } process) return "closed";
        var wire = _editors[role].Wire;
        var hello = await wire.Send(wire.Create("hello"));
        if (hello == null && command == "hello" && OwnedEditor(role) == process)
            hello = await wire.Send(wire.Create("hello"));
        if (OwnedEditor(role) != process) return "closed";
        if (hello == null) return "offline";
        if (hello.Result == "preparing") return "preparing";
        if (hello.Result != "completed") return "rejected";
        if (!hello.Features.Contains(command)) return "unsupported";
        if (command == "hello") return "completed";
        if (command == "locate")
        {
            if (role is not (ToolsFile.WriterRole or ToolsFile.StagerRole) || !Verified(reading)) return "stale";
        }
        else if (command != "focus") return "unsupported";
        var answer = await wire.Send(wire.Create(command, reading?.Line, reading?.Revision ?? 0,
            timeout: command == "locate" ? 1200 : 3000));
        return OwnedEditor(role) == process ? answer?.Result ?? "timeout" : "closed";
    }

    internal bool Verified(PlayerReading? reading) => reading is { Line.Length: > 0, Revision: > 0 } &&
        reading == CurrentReading(true);

    public string? WorkspaceStory(string folder) => _state.SelectedStory(folder);
    public bool FollowPlayer
    {
        get => _state.FollowPlayer;
        set
        {
            _state.SetFollowPlayer(value);
            foreach (var editor in _editors.Values) editor.Followed = null;
        }
    }

    private bool _following;

    // 같은 표시를 다시 보내지 않는다. 편집기가 직접 고른 줄을 다음 틱에 되돌리지 않기 위함이다.
    // 위치 수신만으로 창을 열거나 활성화하거나 저장하지 않는다.
    public async Task<string?> FollowPlayerLine()
    {
        if (_following || !FollowPlayer || !Workspace || !_observe || Saving ||
            _player.Channel is not { } channel || channel.Folder != _state.Projects.FirstOrDefault() ||
            channel.Read() is not { Connected: true, Report: { Line: { } line, Revision: > 0 } report, Request: { Story: { } story } request } ||
            report.Mode is "idle" or "home" or "stand" or "error" || _state.SelectedStory(channel.Folder) != story)
            return null;
        var position = (request.Id, report.Revision);
        var targets = new List<(string Role, EditorWindow Editor)>();
        foreach (var role in new[] { ToolsFile.WriterRole, ToolsFile.StagerRole })
        {
            if (OwnedEditor(role) == null) continue;
            var editor = _editors[role];
            if (editor.Unsupported || editor.Followed == position) continue;
            targets.Add((role, editor));
        }
        if (targets.Count == 0 || Project()?.Project is not { } project || project.Folder != channel.Folder)
            return null;
        _following = true;
        try
        {
            // 원본 확인은 새 위치마다 한 번만 수행하고, 확인 중 재생이 진행되면 다음 위치를 기다린다.
            bool valid = await Task.Run(() => SourceMatches(project, request, report));
            if (!Workspace || !_observe || !FollowPlayer || Saving || _player.Channel != channel ||
                channel.Read() is not { Connected: true } now || now.Request.Id != request.Id ||
                now.Report?.Revision != report.Revision || now.Report.Line != line ||
                !_player.Alive(channel.Folder) || !PlayerLink.IsRunning(channel.Folder)) return null;
            async Task<string?> Deliver(string role, EditorWindow editor)
            {
                if (OwnedEditor(role) != editor.Process) return null;
                editor.Followed = position;
                if (!valid) return "줄 이동 보류 · 원고를 저장·합성하고 다시 재생하세요.";
                var answer = await editor.Wire.Send(editor.Wire.Create("follow", line[5..], report.Revision, 1000));
                if (OwnedEditor(role) != editor.Process) return null;
                string name = role == ToolsFile.WriterRole ? "스토리" : "연출";
                if (answer?.Result == "unsupported") editor.Unsupported = true;
                if (answer?.Result is "preparing" or null && editor.Retries++ < 3)
                {
                    editor.Followed = null;
                    return null;
                }
                editor.Retries = 0;
                return answer?.Result switch
                {
                    "completed" or "busy" => null,
                    "preparing" => "연출 창에서 프로젝트를 확인하고 ‘연출 시작’을 누르세요.",
                    "unsupported" => $"{name} · 현재 줄 따라가기를 지원하는 버전이 필요합니다.",
                    "rejected" => $"{name} · 열린 프로젝트와 이야기를 확인하세요.",
                    _ => $"{name} · 현재 줄 이동 응답이 없습니다."
                };
            }
            var results = await Task.WhenAll(targets.Select(t => Deliver(t.Role, t.Editor)));
            return results.FirstOrDefault(message => message != null);
        }
        finally { _following = false; }
    }
}
