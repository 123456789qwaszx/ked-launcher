using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Input;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Avalonia.Threading;
using Kl.Core;

namespace Kl.App;

internal sealed partial class CompanionWindow : Window
{
    private readonly LauncherSession _session;
    private MainWindow? _manager;
    private readonly TextBlock _note = Look.Label("", 12, Look.Dim);
    private readonly Button _game, _project, _locate;
    private readonly TextBlock _position = Look.Label("", 12, Look.Soft);
    private readonly TextBlock _save = Look.Label("", 12, Look.Soft);
    private readonly StackPanel _commands = new() { Orientation = Orientation.Horizontal, Spacing = 5 };
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(650) };
    private GameState _state;
    private string? _folder;
    private bool _folded;

    private readonly Border _grip = CreateGrip();

    private static Border CreateGrip()
    {
        var dots = new UniformGrid
        {
            Columns = 2, Rows = 3, HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false
        };
        for (int i = 0; i < 6; i++)
            dots.Children.Add(new Border { Width = 3, Height = 3, Margin = new Thickness(2),
                CornerRadius = new CornerRadius(2), Background = Look.Soft });
        var grip = new Border
        {
            Name = "MoveGrip", MinWidth = 36, MinHeight = 32, Child = dots,
            Background = Look.Panel, Cursor = new Cursor(StandardCursorType.SizeAll)
        };
        grip.PointerEntered += (_, _) => grip.Background = Look.TileHover;
        grip.PointerExited += (_, _) => grip.Background = Look.Panel;
        ToolTip.SetTip(grip, "끌어서 도구 모음 이동");
        Avalonia.Automation.AutomationProperties.SetName(grip, "도구 모음 이동");
        return grip;
    }

    internal CompanionWindow(LauncherSession session, bool manage = false)
    {
        _session = session;
        session.Workspace = true;
        session.SaveStatus += ShowSave;
        session.ConfirmBackup = ConfirmBackup;
        Closing += (_, e) =>
        {
            if (_session.Saving || _session.OwnedEditor(ToolsFile.WriterRole) != null)
            {
                // 연결형 Director가 살아 있는 동안 저장 수신기도 유지한다.
                e.Cancel = true;
                if (!_folded) Fold();
                _toggle!.Content = "펼치기 · 저장 연결 유지";
                Note("종료하려면 스토리에서 저장한 뒤 스토리 창을 닫으세요.");
            }
        };
        Closed += (_, _) => { session.ConfirmBackup = null; session.SaveStatus -= ShowSave; session.StopWorkspaceSave(); };
        Title = "KED Studio";
        Background = Look.Nav;
        CanResize = false;
        WindowDecorations = Avalonia.Controls.WindowDecorations.None;
        ShowActivated = false;
        SizeToContent = SizeToContent.WidthAndHeight;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        DockPanel.SetDock(_grip, Dock.Left);
        _grip.PointerPressed += (_, e) =>
        {
            if (!e.GetCurrentPoint(_grip).Properties.IsLeftButtonPressed) return;
            e.Handled = true;
            BeginMoveDrag(e);
        };
        _grip.PointerReleased += (_, _) => PositionBar(false);
        _project = Add("작품", () => ChooseProject(false));
        TrackMenu(ProjectMenu);
        _project.MaxWidth = 174;
        _game = Add("게임 열기", () => Play(), true);
        _locate = Add("이 대사 고치기", Locate);
        BindShortcut(_game, "게임 열기 / 게임으로");
        BindShortcut(_locate, "이 대사 고치기");
        BindShortcut(Add("스토리", () => OpenEditor(ToolsFile.WriterRole)), "스토리");
        BindShortcut(Add("리소스", () => OpenEditor(ToolsFile.AssetsRole)), "리소스");
        BindShortcut(Add("연출", () => OpenEditor(ToolsFile.StagerRole)), "연출");
        BindShortcut(Add("관리", Manage), "관리");
        var settings = Add("•••", () => { });
        var menu = new ContextMenu();
        foreach (var (title, mode) in new[] { ("시작 시 게임 실행", "game"), ("관리로 시작", "manage"), ("기존 방식으로 시작", "classic") })
        {
            var item = new MenuItem { Header = title };
            item.Click += (_, _) => SaveStart(mode, title);
            menu.Items.Add(item);
        }
        ConfigurePlans();
        ConfigureDisplay(menu);
        settings.Click += (_, _) => menu.Open(settings);
        _toggle = Add("접기", Fold);
        BindShortcut(_toggle, "접기 / 펼치기");
        ListenForKeys(this);
        UpdateKeyHints();
        Add("종료", Close);
        _save.IsVisible = false;
        _save.MaxWidth = 640;
        _save.TextWrapping = TextWrapping.Wrap;
        _note.MaxWidth = 640;
        _note.TextTrimming = TextTrimming.CharacterEllipsis;
        var body = new StackPanel { Margin = new Thickness(4, 7, 9, 7), Spacing = 5, Children = { _commands, _position, _save, _note } };
        Content = new DockPanel { Children = { _grip, body } };
        Opened += (_, _) =>
        {
            _session.ObservePlayer(true);
            if (manage) { Refresh(); Manage(); }
            else { Play(true); _restoreFolder = _folder; }
            PositionBar(true);
            _timer.Start();
        };
        _timer.Tick += (_, _) => { Refresh(); WatchWindows(); };
        Closed += (_, _) => { _timer.Stop(); _session.ObservePlayer(false); _manager?.Close(); };
    }

    protected override Type StyleKeyOverride => typeof(Window);

    private Button Add(string label, Action run, bool primary = false)
    {
        var button = Look.Paint(new Button { Content = label, Padding = new Thickness(10, 5), MinHeight = 31 },
            primary ? ButtonKind.Primary : ButtonKind.Text);
        button.Click += (_, _) => run();
        _commands.Children.Add(button);
        return button;
    }

    private void ShowSave(string text)
    {
        _save.Text = text;
        _save.IsVisible = !_folded && text.Length > 0;
        if (_folded && text.Length > 0) ToolTip.SetTip(_toggle, text + " · " + KeyLabel(_keys[^1]));
    }

    private void Note(string text)
    {
        _note.Text = text;
        FormatNote();
        ToolTip.SetTip(_note, text);
    }

    private void FormatNote()
    {
        bool vertical = _commands.Orientation == Orientation.Vertical;
        bool steps = _note.Text?.Contains('\n') == true;
        _note.MaxLines = steps ? 0 : vertical ? 3 : 1;
        _note.TextWrapping = steps || vertical ? TextWrapping.Wrap : TextWrapping.NoWrap;
        if (steps) Dispatcher.UIThread.Post(() => PositionBar(false));
    }

    private Task<bool> ConfirmBackup(string files)
    {
        var cancel = new Button { Content = "보류", IsDefault = true, IsCancel = true };
        var yes = new Button { Content = "원본 백업 후 다시 합성" };
        var dialog = new Window { Title = "게임 원본 변경 감지", Width = 460, SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterScreen, CanResize = false,
            Content = new StackPanel { Margin = new Thickness(20), Spacing = 12, Children =
            {
                new ScrollViewer { MaxHeight = 230, Content = new TextBlock { Text = files, TextWrapping = TextWrapping.Wrap } },
                new TextBlock { Text = "다시 합성하면 수동 변경은 작품의 .ked-backup 폴더에만 남습니다.",
                    TextWrapping = TextWrapping.Wrap },
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Children = { cancel, yes } }
            } } };
        cancel.Click += (_, _) => dialog.Close(false);
        yes.Click += (_, _) => dialog.Close(true);
        return dialog.ShowDialog<bool>(this);
    }

    private void Play(bool initial = false)
    {
        var result = _session.EnterGame(initial);
        Refresh();
        Note(result.Note);
        if (!initial && _folder == null) ChooseProject(true);
    }

    private void Refresh()
    {
        var project = _session.Project()?.Project;
        var state = project == null ? GameState.Closed : _session.InspectGame(project.Folder);
        var location = _session.PositionLabel(state);
        _position.Text = location.Label;
        _position.IsVisible = !_folded && state != GameState.Closed;
        if (_locate.IsEnabled != (location.Available && !_locating))
        {
            _locate.IsEnabled = location.Available && !_locating;
            UpdateKeyHints();
        }
        ToolTip.SetShowOnDisabled(_locate, true);
        if (_folder != project?.Folder) ShowSave("");
        if (_folder == project?.Folder && _state == state && _note.Text?.Length > 0) return;
        _folder = project?.Folder;
        _project.Content = (project?.Name ?? "작품 선택") + " ˅";
        _game.Content = state == GameState.Closed ? "게임 열기" : "게임으로";
        Note(state switch
        {
            GameState.Starting => "실행 요청 중", GameState.Running => "실행 중",
            GameState.Unknown => "외부 게임 확인 필요 · Alt+Tab으로 전환",
            _ => project == null ? "작품 선택에서 견본이나 기존 작품을 여세요." : "게임 종료 · 다시 열 수 있습니다."
        });
        _state = state;
    }

    private bool _locating;
    private async void Locate()
    {
        if (_locating) return;
        var reading = _session.CurrentReading(true);
        if (reading?.Line == null)
        {
            Note(reading?.Message ?? "현재 대사를 확인할 수 없습니다. 스토리로 직접 여세요.");
            return;
        }
        _locating = true;
        try
        {
            Note("대사 확인 중 · " + reading.Line);
            var reply = await EnsureTool(ToolsFile.WriterRole) && IsVisible ?
                await _session.ContactEditor(ToolsFile.WriterRole, "locate", reading) : "offline";
            Note(reply switch
            {
                "completed" => "스토리에서 열림 · " + reading.Line,
                "stale" => "게임 위치가 바뀌었습니다. 현재 대사를 다시 확인하세요.",
                "rejected" => "스토리의 입력과 대사 ID를 확인하세요.",
                _ => "위치 이동 미확인 · 스토리에서 직접 확인하세요."
            });
        }
        finally { _locating = false; }
    }

    private async void OpenEditor(string role)
    {
        if (_session.Workbench() is not { } bench || bench.Project.Folder != _folder)
        {
            Refresh();
            Note("관리에서 작품을 확인하세요.");
            return;
        }
        bool existing = _session.OwnedEditor(role) != null;
        if (!existing)
        {
            var result = _session.OpenTool(role, expected: bench);
            if (!result.Ok) { Note(result.Reason ?? "관리에서 설치 상태를 확인하세요."); return; }
        }
        Note("도구 확인 중");
        var reply = await _session.ContactEditor(role, existing ? "focus" : "hello");
        if (!IsVisible || _folder != bench.Project.Folder) return;
        Note(reply switch
        {
            "completed" => "연결됨 · " + bench.Project.Name,
            "closed" => "도구 종료 · 설치와 버전을 확인하세요.",
            "rejected" => "편집 중인 작품을 확인하세요.",
            _ => "연결 미확인 · 독립 창은 Alt+Tab으로 전환하세요."
        });
    }

    internal MainWindow? Manager => _manager;

    private void Manage() => ShowManager();

    private void ShowManager(Screen? page = null)
    {
        if (_manager == null)
        {
            var created = new MainWindow(_session, null, false, companion: true);
            created.Closed += (_, _) => { _manager = null; Refresh(); };
            ListenForKeys(created);
            _manager = created;
        }
        var manager = _manager;
        if (!manager.IsVisible) manager.Show();
        if (manager.WindowState == WindowState.Minimized) manager.WindowState = WindowState.Normal;
        if (manager.OwnedWindows.FirstOrDefault(w => w.IsVisible) is { } dialog)
        {
            dialog.Activate();
            return;
        }
        if (page.HasValue) manager.Navigate(page.Value);
        manager.Activate();
    }

    private void Fold()
    {
        _folded = !_folded;
        UpdateKeyHints();
        foreach (var control in _commands.Children) control.IsVisible = !_folded || control == _toggle;
        _toggle.Content = _folded ? "펼치기" : "접기";
        _position.IsVisible = !_folded && _state != GameState.Closed;
        _save.IsVisible = !_folded && _save.Text?.Length > 0;
        _note.IsVisible = !_folded;
        Dispatcher.UIThread.Post(() => PositionBar(false));
    }
    private readonly Button _toggle;

    private void SaveStart(string mode, string title)
    {
        try
        {
            Directory.CreateDirectory(WorkspaceStart.Local);
            File.WriteAllText(WorkspaceStart.ModeFile, mode);
            Note("다음 실행 · " + title);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Note("시작 설정을 저장하지 못했습니다."); }
    }

    internal void ReturnToGame()
    {
        if (_folded) Fold();
        WindowState = WindowState.Normal;
        Activate();
        if (_folder != null && _session.InspectGame(_folder) == GameState.Running)
            Note(_session.ShowGame(_folder));
    }
}
