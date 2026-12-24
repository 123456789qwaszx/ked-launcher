using Avalonia.Controls;
using Kl.Core;

namespace Kl.App;

public sealed partial class MainWindow
{
    private readonly bool _launcher;
    private WindowState _beforeWorkspace;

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
        StartExternal(project);
    }

    internal async void StartFirstSample(InstalledTemplate sample)
    {
        var result = await Task.Run(() => _session!.PlayTemplateSample(sample));
        if (!IsVisible) return;
        Rebuild();
        if (!result.Ok) SetStatus("견본을 열 수 없습니다 · " + result.Message);
    }
}
