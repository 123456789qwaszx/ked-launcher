using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Kl.Core;

namespace Kl.App;

internal sealed partial class GameEditorPage : UserControl
{
    private readonly Window _window;
    private readonly LauncherSession _session;
    private readonly ProjectView _project;
    private readonly Action _back;
    private readonly DialogueDocument _document;
    private readonly Button _play;
    private readonly DialogueDraft _draft;
    private DialogueDesign Design => _draft.Design;
    private DialogueSpec Spec => Design.Spec;
    private DialogueValues Values => _compare ? new() : _draft.Current;
    private readonly TextBlock _star = Text("*", Look.Accent, 17);
    private readonly TextBlock _notice = Text(""), _game = Text("게임 종료 · 표시 미확인");
    private readonly Button _undo, _redo, _store, _reset, _compareButton, _propsButton;
    private readonly Border _props;
    private readonly Grid _body = new() { ColumnDefinitions = new("*,252") };
    private readonly StackPanel _fields = new() { Spacing = 2 };
    private bool _compare, _collapsed, _compact, _stored;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(600) };

    private static TextBlock Text(string s, IBrush? brush = null, double size = 13, bool bold = false) =>
        Look.Label(s, size, brush ?? Look.Soft, bold ? FontWeight.SemiBold : FontWeight.Normal);

    private static Button Command(string label, Action run, ButtonKind kind = ButtonKind.Text, string? hint = null)
    {
        var b = Look.Paint(new Button { Content = label, MinHeight = 30, FontSize = 13,
            Padding = new Thickness(10, 3), HorizontalContentAlignment = HorizontalAlignment.Center }, kind);
        b.Click += (_, _) => run();
        if (hint != null) ToolTip.SetTip(b, hint);
        return b;
    }

    private static StackPanel Row(params Control[] controls)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5, VerticalAlignment = VerticalAlignment.Center };
        foreach (var c in controls) row.Children.Add(c);
        return row;
    }

    private static Border Divider() => new() { Height = 16, Width = 1, Margin = new Thickness(6, 0), Background = Look.TileLine };
    private static Border Strip(Control left, Control right, double height = 42, bool above = false)
    {
        var panel = new DockPanel { Margin = new Thickness(12, 0) };
        DockPanel.SetDock(right, Dock.Right);
        panel.Children.Add(right);
        panel.Children.Add(left);
        return new() { Child = panel, Height = height, Background = Look.PanelHead, BorderBrush = Look.Line,
            BorderThickness = above ? new(0, 1, 0, 0) : new(0, 0, 0, 1) };
    }

    internal GameEditorPage(Window window, LauncherSession session, ProjectView project, string label,
        DialogueDocument document, Action back)
    {
        _window = window;
        _session = session;
        _project = project;
        _back = back;
        _document = document;
        _draft = document.Draft;
        Focusable = true;
        Background = Look.Body;
        _undo = Command("실행 취소", () => History(true), hint: "Ctrl+Z");
        _redo = Command("다시 실행", () => History(false), hint: "Ctrl+Y");
        _store = Command("저장", () => Save(), ButtonKind.Outline, "Ctrl+S");
        _store.MinWidth = 66;
        _play = Command("게임에서 확인", CheckGame, ButtonKind.Primary);
        _propsButton = Command("속성", () => { _collapsed = !_collapsed; ArrangeColumns(); });
        var title = Text(project.Name, Look.Text, 14, true);
        title.TextTrimming = TextTrimming.CharacterEllipsis;
        ToolTip.SetTip(title, project.Name);
        var top = Strip(Row(Command("‹  프로젝트", back, ButtonKind.Link), Divider(), title, _star, Text("/", Look.Faint),
            Text("게임 구성", Look.Text, 14, true)), Row(_propsButton, _undo, _redo, Divider(), _store, _play), 48);
        top.Background = Look.Nav;
        _compareButton = Command("기본값 비교", ToggleCompare, ButtonKind.Outline);
        _reset = Command("이 화면 기본값 복원", Reset, ButtonKind.Outline);
        _reset.HorizontalAlignment = HorizontalAlignment.Stretch;
        _reset.Margin = new Thickness(14, 10);
        _props = Properties();
        Grid.SetColumn(_props, 1);
        _body.Children.Add(Preview());
        _body.Children.Add(_props);
        _notice.TextTrimming = TextTrimming.CharacterEllipsis;
        var summary = Text(label, Look.Dim, 12);
        summary.TextTrimming = TextTrimming.CharacterEllipsis;
        summary.MaxWidth = 220;
        var state = new DockPanel();
        var identity = Row(summary, Divider());
        DockPanel.SetDock(identity, Dock.Left);
        state.Children.Add(identity);
        state.Children.Add(_notice);
        var bottom = Strip(state, Row(Divider(), _game), 30, true);
        var shell = new DockPanel();
        DockPanel.SetDock(top, Dock.Top);
        DockPanel.SetDock(bottom, Dock.Bottom);
        shell.Children.Add(top);
        shell.Children.Add(bottom);
        shell.Children.Add(_body);
        Content = shell;
        SizeChanged += (_, _) =>
        {
            title.MaxWidth = Math.Clamp(Bounds.Width - 670, 90, 380);
            _compact = Bounds.Width < 940;
            ArrangeColumns();
        };
        _timer.Tick += (_, _) => RefreshGame();
        Loaded += (_, _) => { RefreshGame(); _timer.Start(); };
        Unloaded += (_, _) => { _timer.Stop(); ReleasePictures(); };
        Refresh();
    }

    private void ArrangeColumns()
    {
        _propsButton.IsVisible = _compact;
        _props.IsVisible = !_compact || !_collapsed;
        _body.ColumnDefinitions[1].Width = new GridLength(_props.IsVisible ? Bounds.Width < 1100 ? 222 : 252 : 0);
        _screenName.IsVisible = Bounds.Width >= 940 || !_props.IsVisible;
    }

    private void RefreshGame()
    {
        var status = _session.InspectGame(_project.Folder);
        var result = _session.DialogueStatus(_document);
        var rejected = result?.State == "rejected";
        _game.Foreground = rejected ? Look.Blocked : Look.Soft;
        var label = result?.State switch
        {
            "rejected" => "저장본 거절",
            "displayed" => "저장본 표시 확인",
            "pending" => "표시 대기 중",
            _ => "표시 미확인"
        };
        foreach (var (part, row) in _rows)
        {
            var key = part.ToString().ToLowerInvariant();
            var error = rejected && (key == result!.Property || result.Property == "dialogue");
            row.Rejection.IsVisible = error;
            if (error) row.Rejection.Text = "저장본 · " + result!.Reason;
        }
        _game.Text = (status switch
        {
            GameState.Running => "게임 실행 중", GameState.Closed => "게임 종료",
            GameState.Starting => "게임 시작 중", _ => "연결 확인 중"
        }) + "  ·  " + label;
    }

    private void Notice(string message, bool error = false)
    {
        if (!error && _document.Warning != null) { message = _document.Warning; error = true; }
        _notice.Text = message;
        _notice.Foreground = error ? Look.Blocked : Look.Soft;
        ToolTip.SetTip(_notice, message);
    }

    private void Refresh()
    {
        _star.IsVisible = Unsaved;
        _undo.IsEnabled = !_compare && _draft.CanUndo;
        _redo.IsEnabled = !_compare && _draft.CanRedo;
        _store.IsEnabled = !_compare && Unsaved;
        _play.IsEnabled = !_compare;
        _reset.IsEnabled = !_compare && _draft.Current != new DialogueValues();
        _fields.IsEnabled = !_compare;
        _compareButton.Content = _compare ? "수정본 보기" : "기본값 비교";
        Look.Paint(_compareButton, _compare ? ButtonKind.Primary : ButtonKind.Outline);
        Notice(_compare ? "기본값 비교 중 · 읽기 전용" : Unsaved ? "저장하지 않은 변경 사항" :
            _stored ? "작품에 저장했습니다" : "저장본과 일치");
        UpdateFields();
        Draw();
    }

    private void ToggleCompare()
    {
        if (!CommitInputs()) return;
        _compare = !_compare;
        Refresh();
    }

    private void History(bool undo)
    {
        if (_compare || !CommitInputs()) return;
        if (undo) _draft.Undo();
        else _draft.Redo();
        Refresh();
    }

    private bool Save()
    {
        if (_compare || !CommitInputs() || _pointer != null) return false;
        if (_session.SaveDialogue(_document) is { } problem) { Notice(problem, true); return false; }
        _stored = true;
        Refresh();
        RefreshGame();
        return true;
    }

    private async void CheckGame()
    {
        if (_compare || !CommitInputs()) return;
        if (Unsaved && (await Ask("게임에서 확인", "변경 사항을 저장하고 게임을 열까요?", "저장 후 열기") != 1 || !Save())) return;
        if (_session.Project()?.Project?.Folder != _project.Folder) { Notice("작품이 변경되었습니다.", true); return; }
        if (_session.CheckDialogue(_document) is { } error) { Notice(error, true); return; }
        var action = _session.EnterGame();
        Notice(action.State == GameState.Starting ? "대화 화면이 표시되면 적용 결과를 확인합니다." : action.Note);
        RefreshGame();
    }

    internal bool HandleKey(Key key, KeyModifiers modifiers)
    {
        if (key == Key.Escape && modifiers == KeyModifiers.None)
        {
            if (_pointer != null) Finish(false);
            else if (_sample.IsDropDownOpen || _aspect.IsDropDownOpen) return false;
            else if (_compare) ToggleCompare();
            else if (_bottom.Box.IsFocused || _size.Box.IsFocused) { CancelInputs(); Focus(); }
            else _back();
            return true;
        }
        if (modifiers != KeyModifiers.Control || _compare || _pointer != null) return false;
        if (key == Key.S) { Save(); return true; }
        if (key is not (Key.Z or Key.Y) || _bottom.Box.IsFocused || _size.Box.IsFocused) return false;
        History(key == Key.Z);
        return true;
    }

    internal async Task<bool> CanLeave()
    {
        if (_pointer != null) Finish(false);
        if (!Unsaved) return true;
        return await Ask("게임 구성", "게임 구성의 변경 사항을 저장할까요?", "저장", true) switch
        {
            1 => Save(), 2 => true, _ => false,
        };
    }

    private async void Reset()
    {
        if (await Ask("대화 화면", "그림, 아래 여백, 본문 크기를 모두 기본값으로 복원할까요?", "복원") != 1) return;
        _imageError.IsVisible = false;
        _draft.Change(new());
        CancelInputs();
    }

    private Task<int> Ask(string title, string message, string ok, bool discard = false)
    {
        var dialog = new Window { Title = title, Background = Look.Body, Width = 420, SizeToContent = SizeToContent.Height,
            CanResize = false, WindowStartupLocation = WindowStartupLocation.CenterOwner, ShowInTaskbar = false };
        var cancel = Command("취소", () => dialog.Close(0), ButtonKind.Outline);
        cancel.IsCancel = true;
        var buttons = Row(cancel);
        buttons.HorizontalAlignment = HorizontalAlignment.Right;
        if (discard) buttons.Children.Add(Command("저장 안 함", () => dialog.Close(2)));
        buttons.Children.Add(Command(ok, () => dialog.Close(1), ButtonKind.Primary));
        dialog.Content = new StackPanel { Margin = new Thickness(20), Spacing = 24, Children = { Text(message, Look.Text, 14), buttons } };
        return dialog.ShowDialog<int>(_window);
    }
}
