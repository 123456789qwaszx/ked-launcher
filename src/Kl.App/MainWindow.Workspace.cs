using Avalonia.Controls;
using Kl.Core;

namespace Kl.App;

public sealed partial class MainWindow
{
    private WindowState _beforeWorkspace;

    internal void BringLauncherForward()
    {
        if (WindowState == WindowState.Minimized)
            WindowState = _beforeWorkspace == WindowState.Maximized ? WindowState.Maximized : WindowState.Normal;
        if (OwnedWindows.FirstOrDefault(w => w.IsVisible) is { } dialog) dialog.Activate();
        else Activate();
    }

    private void StartWorkspace(ProjectView project, bool justCreated = false)
    {
        if (_session == null) return;
        SetStatus("");
        var plan = _session.Startup();
        if (plan.Action != StartAction.OpenProject || plan.Project?.Folder != project.Folder)
        {
            Go(Screen.Projects);
            WorkspaceFailure(plan.Reason, justCreated);
            return;
        }

        if (!_session.TryAttachWorkspace(project.Folder))
        {
            Rebuild();
            WorkspaceFailure("작업 공간을 열 프로젝트를 다시 확인하세요.", justCreated);
            return;
        }
        StartExternal(project, justCreated: justCreated);
    }

    private void WorkspaceFailure(string reason, bool justCreated)
    {
        SetStatus(justCreated
            ? $"작품을 만들었지만 작업 공간을 열지 못했습니다. 목록에서 ‘작업 공간 열기’로 다시 시도하세요. · {reason}"
            : reason);
    }

    internal async void StartFirstSample(InstalledTemplate sample)
    {
        var result = await Task.Run(() => _session!.PlayTemplateSample(sample));
        if (!IsVisible) return;
        Rebuild();
        if (result.Ok) _playedSample = sample.Fingerprint;
        else SetStatus("견본을 열 수 없습니다 · " + result.Message);
    }
}
