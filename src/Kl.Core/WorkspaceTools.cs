using Ked.Workspace;

namespace Kl.Core;

public sealed partial class LauncherSession
{
    public bool Workspace { get; set; }
    private sealed record EditorWindow(string Folder, string? Story, string Path, IStartedProcess Process, WorkspaceWire Wire);
    private readonly Dictionary<string, EditorWindow> _editors = [];

    public IStartedProcess? OwnedEditor(string role)
    {
        if (!_editors.TryGetValue(role, out var editor)) return null;
        if (editor.Process.HasExited) { _editors.Remove(role); return null; }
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
        if (picked == null) return new(false, "게임 구성의 도구 화면에서 해당 도구를 설치하세요.");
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
        return new(true);
    }

    public bool WorkspaceInUse(string folder) => Saving || ActiveEditors || GameRunning(folder);

    internal bool ActiveEditors => _editors.Values.Any(e => !e.Process.HasExited);

    public async Task<string> ContactEditor(string role, string command, PlayerReading? reading = null)
    {
        if (OwnedEditor(role) is not { } process) return "closed";
        var wire = _editors[role].Wire;
        var hello = await wire.Send(wire.Create("hello"));
        if (hello == null && command == "hello" && OwnedEditor(role) == process)
            hello = await wire.Send(wire.Create("hello"));
        if (OwnedEditor(role) != process) return "closed";
        if (hello == null) return "offline";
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
}
