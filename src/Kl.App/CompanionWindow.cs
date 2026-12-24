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
    private readonly bool _refreshManager;
    private readonly bool _hosted;
    private readonly TextBlock _note = Look.Label("", 12, Look.Dim);
    private readonly Button _game, _locate;
    private readonly Dictionary<string, Button> _editors = [];
    private bool _checkingEditor;
    private readonly TextBlock _position = Look.Label("", 12, Look.Soft);
    private readonly TextBlock _save = Look.Label("", 12, Look.Soft);
    private readonly StackPanel _commands = new() { Orientation = Orientation.Horizontal, Spacing = 5 };
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(650) };
    private GameState _state;
    private string? _folder;
    private StartAction _action;
    private bool _preparing;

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

    internal CompanionWindow(LauncherSession session, bool manage = false, bool refreshManager = false, MainWindow? launcher = null)
    {
        _session = session;
        _refreshManager = refreshManager;
        _manager = launcher;
        _hosted = launcher != null;
        session.Workspace = true;
        session.SaveStatus += ShowSave;
        session.ConfirmBackup = ConfirmBackup;
        Closing += (_, e) =>
        {
            if (_preparing || _checkingEditor) { e.Cancel = true; return; }
            if (_session.Saving || _session.OwnedEditor(ToolsFile.WriterRole) != null)
            {
                // 연결형 Director가 살아 있는 동안 저장 수신기도 유지한다.
                e.Cancel = true;
                Note(_session.Saving ? "저장 중입니다. 저장이 끝난 뒤 다시 종료하세요."
                    : "저장 연결 유지 중 · 스토리에서 저장한 뒤 스토리 창을 닫으세요.");
            }
            else if (!_hosted && _session.EditingTemplate)
            {
                e.Cancel = true;
                Note("템플릿 편집기를 먼저 닫으세요.");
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
        var configure = Add(_hosted ? "런처" : "게임 구성", Manage);
        AddTemplate();
        _game = Add("게임 열기", Play, true);
        _locate = Add("이 대사 고치기", Locate);
        Add("현재 장면", ShowScene);
        BindShortcut(_game, "새 프로젝트 / 게임 열기");
        BindShortcut(_locate, "이 대사 고치기");
        BindShortcut(_editors[ToolsFile.WriterRole] = Add("스토리", () => OpenEditor(ToolsFile.WriterRole)), "스토리");
        BindShortcut(_editors[ToolsFile.AssetsRole] = Add("리소스", () => OpenEditor(ToolsFile.AssetsRole)), "리소스");
        BindShortcut(_editors[ToolsFile.StagerRole] = Add("연출", () => OpenEditor(ToolsFile.StagerRole)), "연출");
        BindShortcut(configure, _hosted ? "런처" : "게임 구성");
        var settings = Add("설정", ShowSettings);
        const string gear = "M9 2h6l.5 3 2 1 3-1 2 5-2.5 2v1l2.5 2-2 5-3-1-2 1-.5 2H9l-.5-2-2-1-3 1-2-5L4 13v-1l-2.5-2 2-5 3 1 2-1z M8.5 12a3.5 3.5 0 1 0 7 0a3.5 3.5 0 1 0 -7 0";
        settings.Content = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 6,
            Children = { Look.Icon(gear, Look.Soft, 16), Look.Label("설정", 14, Look.Soft) }
        };
        Avalonia.Automation.AutomationProperties.SetName(settings, "설정");
        BindShortcut(settings, "설정 · 작업 공간 배치");
        Screens.Changed += ScreensChanged;
        Closed += (_, _) => Screens.Changed -= ScreensChanged;
        ListenForKeys(this);
        if (launcher != null) ListenForKeys(launcher);
        UpdateKeyHints();
        var close = Add("×", Close);
        close.FontSize = 20;
        close.Width = 34;
        close.Padding = new Thickness(0);
        close.HorizontalContentAlignment = HorizontalAlignment.Center;
        close.VerticalContentAlignment = VerticalAlignment.Center;
        ToolTip.SetTip(close, "도구 모음 닫기");
        Avalonia.Automation.AutomationProperties.SetName(close, "도구 모음 닫기");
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
            Start(manage);
            PositionBar(true);
            _timer.Start();
        };
        _timer.Tick += async (_, _) =>
        {
            Refresh();
            WatchWindows();
            if (!_locating && _state == GameState.Running && await _session.FollowPlayerLine() is { } message && IsVisible)
                Note(message);
        };
        Closed += (_, _) =>
        {
            _timer.Stop();
            _session.ObservePlayer(false);
            if (!_hosted) _manager?.Close();
            _manager = null;
        };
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
        _save.IsVisible = text.Length > 0;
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

    private async void Start(bool manage)
    {
        var plan = _session.BeginStartup(manage);
        Refresh(plan);
        if (manage) { Manage(); return; }
        if (plan.Action == StartAction.OpenProject)
        {
            Play();
            _restoreFolder = _folder;
        }
        else if (plan.Action == StartAction.PlaySample)
        {
            _preparing = true;
            _commands.IsEnabled = false;
            PlayResult result;
            try { result = await Task.Run(() => _session.PlayTemplateSample(plan.Game!)); }
            finally { _preparing = false; _commands.IsEnabled = true; }
            Refresh();
            if (!result.Ok) Note("견본을 열 수 없습니다 · " + result.Message);
        }
    }

    private void Play()
    {
        var plan = _session.Startup();
        // 화면이 바뀌는 사이 누른 단추로 다른 작품을 시작하지 않는다.
        if (plan.Action != _action || plan.Project?.Folder != _folder) { Refresh(plan); return; }
        if (_state == GameState.Closed && plan.Action != StartAction.OpenProject)
        {
            if (plan.Action == StartAction.ShowSample) { Note(_session.ShowSample()); return; }
            Manage();
            if (_manager is { } manager && !manager.OwnedWindows.Any(w => w.IsVisible))
                manager.OpenStartAction(plan);
            return;
        }
        var result = _session.EnterGame(_state != GameState.Closed ? _folder : null);
        Refresh();
        if (result.State != GameState.Starting) Note(result.Note);
    }

    private void Refresh(StartPlan? plan = null)
    {
        if (_preparing) return;
        plan ??= _session.Startup();
        var project = plan.Project;
        var state = project == null ? GameState.Closed : _session.InspectGame(project.Folder);
        var location = _session.PositionLabel(state);
        var story = project == null ? null : _session.WorkspaceStory(project.Folder);
        var context = story == null ? project?.Name : $"{project!.Name} / {story}";
        _position.Text = context == null ? location.Label : $"{context} · {location.Label}";
        ToolTip.SetTip(_position, project?.Folder);
        _position.Foreground = location.Available ? Look.OkText : Look.Soft;
        _position.IsVisible = state != GameState.Closed;
        if (_locate.IsEnabled != (location.Available && !_locating))
        {
            _locate.IsEnabled = location.Available && !_locating;
            UpdateKeyHints();
        }
        ToolTip.SetShowOnDisabled(_locate, true);
        if (_folder != project?.Folder) ShowSave("");
        bool changed = UpdateTemplate(plan);
        if (!changed && _action == plan.Action && _folder == project?.Folder && _state == state && _note.Text?.Length > 0) return;
        _action = plan.Action;
        _folder = project?.Folder;
        _game.Content = state == GameState.Closed ? plan.Command : "게임으로";
        UpdateKeyHints();
        _manager?.RefreshStart();
        Note(state switch
        {
            GameState.Starting or GameState.Running => $"작품 · {project!.Name}",
            GameState.Unknown => "외부 게임 확인 필요 · Alt+Tab으로 전환",
            _ when _display?.Color != Look.Ok => _display?.Detail ?? plan.Reason,
            _ => plan.Reason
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
                "busy" => "스토리에서 입력을 마치고 저장한 뒤 다시 시도하세요.",
                "rejected" => "스토리의 입력과 대사 ID를 확인하세요.",
                _ => "위치 이동 미확인 · 스토리에서 직접 확인하세요."
            });
        }
        finally { _locating = false; }
    }

    private async Task<bool> PrepareEditor(WorkbenchView bench, string role, Window? owner = null)
    {
        var tool = bench.Tools.FirstOrDefault(t => t.Role == role);
        if (tool == null || tool.Installed || tool.Problem != null || tool.Path == null) return true;
        if (_checkingEditor) return false;
        _checkingEditor = true;
        try
        {
            owner ??= SettingsWindow is { IsVisible: true } settings ? settings : this;
            return await EditorInstall.Ensure(owner, _session, bench, tool, Note,
                () => IsVisible && _folder == bench.Project.Folder);
        }
        finally
        {
            _checkingEditor = false;
            _manager?.RefreshEditors();
        }
    }

    private async void OpenEditor(string role)
    {
        if (_session.Workbench() is not { } bench || bench.Project.Folder != _folder)
        {
            Refresh();
            Note("게임 구성에서 작품을 확인하세요.");
            return;
        }
        bool existing = _session.OwnedEditor(role) != null;
        if (!existing)
        {
            if (!await PrepareEditor(bench, role)) return;
            var result = _session.OpenTool(role, expected: bench);
            if (!result.Ok) { Note(result.Reason ?? "게임 구성에서 설치 상태를 확인하세요."); return; }
        }
        Note("도구 확인 중");
        var reply = await _session.ContactEditor(role, existing ? "focus" : "hello");
        if (!IsVisible || _folder != bench.Project.Folder) return;
        Note(reply switch
        {
            "completed" => "연결됨 · " + bench.Project.Name,
            "preparing" => "연출 창에서 프로젝트를 확인하고 ‘연출 시작’을 누르세요.",
            "closed" => "도구 종료 · 설치와 버전을 확인하세요.",
            "rejected" => "편집 중인 작품을 확인하세요.",
            _ => "연결 미확인 · 독립 창은 Alt+Tab으로 전환하세요."
        });
    }

    internal MainWindow? Manager => _manager;

    private void Manage()
    {
        if (_hosted)
        {
            _manager?.BringLauncherForward();
            return;
        }
        if (_manager == null)
        {
            var created = new MainWindow(_session, null, _refreshManager, companion: true) { ShowWorkspaceSettings = ShowSettings };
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
        manager.Activate();
    }

    internal void ReturnToGame()
    {
        if (OwnedWindows.FirstOrDefault(w => w.IsVisible) is { } dialog) { dialog.Activate(); return; }
        WindowState = WindowState.Normal;
        Activate();
        if (_folder != null && _session.InspectGame(_folder) == GameState.Running)
            Note(_session.ShowGame(_folder));
        else if (_action == StartAction.ShowSample) Note(_session.ShowSample());
    }
}
