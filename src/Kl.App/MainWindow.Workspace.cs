using Avalonia.Controls;
using Kl.Core;

namespace Kl.App;

public sealed partial class MainWindow
{
    private readonly bool _launcher;
    private CompanionWindow? _workspace;
    private WindowState _beforeWorkspace;
    internal CompanionWindow? WorkspaceWindow => _workspace;

    internal void BringLauncherForward()
    {
        if (WindowState == WindowState.Minimized)
            WindowState = _beforeWorkspace == WindowState.Maximized ? WindowState.Maximized : WindowState.Normal;
        if (OwnedWindows.FirstOrDefault(w => w.IsVisible) is { } dialog) dialog.Activate();
        else Activate();
    }

    private void StartWorkspace(ProjectView project)
    {
        if (_session == null) return;
        if (_workspace != null) { _workspace.ReturnToGame(); return; }
        SetStatus("");
        _choosingTemplate = false;
        var plan = _session.Startup();
        if (plan.Action != StartAction.OpenProject || plan.Project?.Folder != project.Folder)
        {
            Go(Screen.Projects);
            SetStatus(plan.Reason);
            return;
        }

        if (!_session.TryAttachWorkspace(project.Folder))
        {
            Rebuild();
            SetStatus("작업 공간을 열 프로젝트를 다시 확인하세요.");
            return;
        }
        if (File.Exists(WorkbenchExe))
        {
            StartExternal(project);
            return;
        }
        var bar = new CompanionWindow(_session, launcher: this);
        _workspace = bar;
        ShowWorkspaceSettings = bar.ShowSettings;
        bar.Closed += (_, _) =>
        {
            _workspace = null;
            ShowWorkspaceSettings = null;
            _session.DetachWorkspace();
            if (!IsVisible) return;
            Rebuild();
            SetStatus("");
            BringLauncherForward();
        };
        Go(Screen.Projects);
        _beforeWorkspace = WindowState;
        bar.Show();
        if (_session.InspectGame(project.Folder) is GameState.Starting or GameState.Running)
            WindowState = WindowState.Minimized;
        else
            SetStatus("작업 공간을 열었습니다. 게임 실행 상태는 도구 모음에서 확인하세요.");
    }

    private bool LeaveWorkspaceFor(string folder)
    {
        if (_workspace == null || _session?.WorkspaceFolder is not { } current || current == folder) return true;
        if (_session.WorkspaceInUse(current) || _workspace.OwnedWindows.Any(w => w.IsVisible))
        {
            SetStatus("기존 작업을 저장하고 게임과 편집기 창을 닫아 주세요.");
            return false;
        }
        _workspace.Close();
        return _workspace == null;
    }
}
