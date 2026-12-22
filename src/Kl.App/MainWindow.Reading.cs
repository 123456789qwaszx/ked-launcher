#if K05_MODULES
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Ked.Studio.Contract;
using Kl.Core;

namespace Kl.App;

public sealed partial class MainWindow
{
    private readonly Border _readingBar = new()
    {
        Background = Look.Panel, Padding = new Thickness(16, 8), IsVisible = false,
        BorderBrush = Look.Line, BorderThickness = new Thickness(0, 1, 0, 0)
    };
    private readonly TextBlock _where = Look.Label("", Look.BodySize, Look.Text, FontWeight.SemiBold);
    private readonly TextBox _trial = Look.PaintBox(new TextBox
    {
        PlaceholderText = "화면에서만 확인할 본문 · 원고에 저장되지 않습니다", MaxLength = 400,
        Margin = new Thickness(0, 0, 10, 0)
    });
    private PlayerReading? _shown, _editing;
    private Button _openReading = null!, _tryText = null!, _applyText = null!;
    private DockPanel _trialRow = null!;

    private void BuildReadingBar(DockPanel shell)
    {
        if (_session == null) return;
        if (!_companion) _session.ObservePlayer(true);
        _openReading = ModuleButton("스토리 열기", _ => OpenReading());
        _tryText = ModuleButton("문구 시험", _ =>
        {
            if (_shown is not { CanReplace: true } || _session.CurrentReading(true) != _shown)
            {
                RefreshReading();
                return;
            }
            _editing = _shown;
            RefreshReading();
            _trial.Focus();
        });
        _applyText = ModuleButton("화면에만 적용", _ =>
        {
            if (_editing == null) return;
            var error = _session.TryDisplayText(_editing, _trial.Text ?? "");
            if (error == null) EndTrial();
            SetStatus(error ?? "문구 요청을 보냈습니다. 원고와 재생본은 저장하지 않았습니다.");
            RefreshReading();
        });
        var cancel = ModuleButton("취소", _ => { EndTrial(); RefreshReading(); });
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { _tryText, _openReading } };
        DockPanel.SetDock(actions, Dock.Right);
        _where.TextWrapping = TextWrapping.Wrap;
        var row = new DockPanel { Children = { actions, _where } };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { _applyText, cancel } };
        DockPanel.SetDock(buttons, Dock.Right);
        _trialRow = new DockPanel { IsVisible = false, Children = { buttons, _trial } };
        _readingBar.Child = new StackPanel { Spacing = 8, Children = { row, _trialRow } };
        DockPanel.SetDock(_readingBar, Dock.Bottom);
        shell.Children.Add(_readingBar);
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
        timer.Tick += (_, _) => RefreshReading();
        Opened += (_, _) => timer.Start();
        Closed += (_, _) => { timer.Stop(); if (!_companion) _session.ObservePlayer(false); };
    }

    private void EndTrial()
    {
        _editing = null;
        _trial.Text = "";
    }

    internal void RefreshReading()
    {
        if (_session == null) return;
        _refreshGame?.Invoke();
        CheckDialogue();
        var current = _session.CurrentReading();
        if (_editing != null && _editing.Request != current?.Request) EndTrial();
        _shown = current;
        _readingBar.IsVisible = current != null &&
            _screen is Screen.Workbench or Screen.ModuleDirector or Screen.ModuleTools;
        if (current == null) return;
        if (current.Line != null && (_status.Text == "재생 요청을 보냈습니다." ||
            current.Edit > 0 && _status.Text?.StartsWith("문구 요청을 보냈습니다.", StringComparison.Ordinal) == true))
            SetStatus(string.Empty);
        _trialRow.IsVisible = _editing != null;
        _applyText.IsEnabled = _editing == current && current.CanReplace;
        _tryText.IsVisible = _editing == null && current.CanReplace;
        _openReading.Content = current.Line == null ? "스토리 열기" : "스토리에서 고치기";
        _where.Foreground = current.Line == null ? Look.Dim : Look.Text;
        _where.Text = _editing != null && _editing != current
            ? "표시된 줄이 바뀌었습니다. 이전 문구를 새 줄에 적용할 수 없습니다."
            : current.Message;
    }

    private void OpenReading()
    {
        var confirmed = _session!.CurrentReading(true);
        bool jump = _shown is { Line: not null } && _shown == confirmed;
        Navigate(Screen.ModuleDirector);
        if (_active?.Screen != Screen.ModuleDirector) return;
        if (!jump || confirmed != _session.CurrentReading(true))
        {
            SetStatus("현재 대사의 위치를 확인할 수 없습니다. 스토리에서 직접 찾아주세요.");
            return;
        }
        MoveModule(new Target(confirmed!.Line));
    }
}
#endif
