using Avalonia.Controls;
using Avalonia.Threading;
using Kl.Core;

namespace Kl.App;

public sealed partial class MainWindow
{
    private readonly Control _shell;
    private Button? _configure;
    internal GameEditorPage? Editor { get; private set; }
    private bool _leaving;

    private void OpenEditor(ProjectView project, PlayerSelection choice)
    {
        if (Editor != null || _session == null || !CanChangeProject()) return;
        var (document, problem) = _session.OpenDialogue(project, choice);
        if (document == null) { SetStatus(problem!); return; }
        try
        {
            Content = Editor = new GameEditorPage(this, _session, project, choice.Package!.Label, document, () => LeaveEditor(false));
            Dispatcher.UIThread.Post(() => Editor?.Focus());
        }
        catch (Exception e) when (e is ArgumentException or IOException or InvalidDataException)
        {
            SetStatus("편집 그림을 열 수 없습니다 · " + e.Message);
        }
    }

    private void EditorClosing(object? sender, WindowClosingEventArgs e)
    {
        if (Editor == null || !Editor.Unsaved) return;
        e.Cancel = true;
        if (!_leaving) Dispatcher.UIThread.Post(() => LeaveEditor(true));
    }

    internal async void LeaveEditor(bool close, Action? after = null)
    {
        if (Editor == null || _leaving) return;
        _leaving = true;
        try
        {
            if (!await Editor.CanLeave()) return;
            Editor = null;
            Content = _shell;
            Rebuild();
            if (close) { Close(); if (!IsVisible) after?.Invoke(); }
            else Dispatcher.UIThread.Post(() => _configure?.Focus());
        }
        finally { _leaving = false; }
    }
}
