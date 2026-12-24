using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using Kl.Core;

namespace Kl.App;

/// <summary>관리창의 프로젝트·템플릿과 하위 화면.</summary>
internal enum Screen
{
    /// <summary>프로젝트 목록 — 고르고 · 만들고 · 더하는 곳.</summary>
    Projects,

    /// <summary>작업대 — 프로젝트 하나. 툴은 여기서 그 프로젝트로 연다.</summary>
    Workbench,

    Templates,
    Settings,
    Library,
    Studio,
#if K05_MODULES
    ModuleAssets, ModuleDirector, ModuleTools, Distribution,
#endif
#if K05_ASSETS
    Assets,
#endif

    /// <summary>툴 — 깔고 · 판을 고르고 · 지우는 곳.</summary>
    Tools,
}

/// <summary>
/// 런처의 창 하나(docs/SPEC.md §8) — 프로젝트와 템플릿 탭 · 설정 · 본문 · 알림 줄.
/// 화면은 <see cref="LauncherSession"/>이 말하는 것을 그리고, 누른 것을 그대로 건넨다. 일이 있을 때마다 지금 화면을 통째로 다시 짓는다.
/// 화면마다 <c>MainWindow.Projects.cs</c> · <c>MainWindow.Workbench.cs</c> · <c>MainWindow.Tools.cs</c>, 누른 뒤의 일은 <c>MainWindow.Actions.cs</c>.
/// </summary>
public sealed partial class MainWindow : Window
{
    private readonly LauncherSession? _session;
    private readonly bool _companion;
    private readonly bool _refreshOnOpen;
    private readonly Border _body = new();
    private readonly TextBlock _context = Look.Label("", Look.Caption, Look.Dim);
    private readonly TextBlock _status = new() { FontSize = 12, Foreground = Look.Dim, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
    private readonly Button _selfNotice = Look.Paint(new Button { FontSize = 12, IsVisible = false, Padding = new Thickness(8, 2), MinHeight = 24 }, ButtonKind.Link);
    private readonly CardView _nav = new("nav");
    private readonly Dictionary<string, Button> _navButtons = new(StringComparer.Ordinal);
    private readonly Ellipse _toolsDot = Look.Dot(Look.Accent);
    private Button _guide = new() { IsVisible = false };
    private Screen _screen;
    private Screen _settingsReturn = Screen.Projects;
    private Screen _importReturn = Screen.Projects;
    private string _signature = string.Empty;
    private readonly Border _statusBar = new() { Height = 32, Padding = new Thickness(16, 0), Background = Look.Nav,
        BorderThickness = new Thickness(0, 1, 0, 0), BorderBrush = Look.Line, IsVisible = false };
    private bool _narrow;
    private PixelPoint _normalPosition;
    private Size _normalSize;

    /// <summary>이보다 좁은 창에서는 툴 줄의 작은 글을 숨기고 칸을 줄인다.</summary>
    internal const double NarrowWidth = 1040;

    /// <summary>실제 창 — exe 곁의 <c>tools.json</c>으로 연다. 읽지 못하면 그 까닭만 보인다.</summary>
    public MainWindow()
        : this(OpenSession(out string? problem), problem, refreshOnOpen: true, launcher: true)
    {
    }

    internal MainWindow(LauncherSession? session, string? startProblem, bool refreshOnOpen, bool companion = false, bool launcher = false)
    {
        _session = session;
        _launcher = launcher;
        _companion = companion || launcher;
        if (!companion) session?.BeginStartup(manage: true);
        _refreshOnOpen = refreshOnOpen && startProblem == null;

        Title = "KED 런처";
        Width = 1280;
        Height = 800;
        MinWidth = 820;
        MinHeight = 520;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = Look.Body;
        RestorePlacement();
        _narrow = Width < NarrowWidth;

        _screen = session?.Project()?.Project is not null ? Screen.Workbench : Screen.Projects;
#if K05_MODULES
        if (launcher) _screen = Screen.Projects;
#else
        if (_companion) _screen = Screen.Projects;
#endif
        Content = BuildShell();
        Closing += (_, e) =>
        {
            if (_session?.EditingTemplate != true) return;
            e.Cancel = true;
            SetStatus("템플릿 편집기를 먼저 닫으세요.");
        };
        Opened += (_, _) => { if (_session?.PendingEdits() is { } note) SetStatus(note); };

        _selfNotice.Click += (_, _) => OpenSelfPage();

        if (startProblem is not null)
        {
            SetStatus(startProblem);
        }
        else if (session?.WriteProblem is { } writeProblem)
        {
            SetStatus($"런처 폴더에 쓸 수 없다 — 쓸 수 있는 폴더에 풀어 주세요({writeProblem})");
        }

        Rebuild();
        WireKeys();
        Opened += OnOpened;
        Opened += (_,_) => TrackWorkbench();
#if K05_MODULES
        Closing += (_, e) => { if (!e.Cancel && !CloseModules()) e.Cancel = true; };
#endif
        Closing += (_, e) =>
        {
            if (e.Cancel) return;
            if (_startingRemote || Remote?.Visible == true)
            {
                e.Cancel = true;
                SetStatus("작업 공간을 먼저 닫아 주세요.");
                if (Remote != null) _ = SendRemote("Activate");
                return;
            }
            if (_workspace != null)
            {
                e.Cancel = true;
                SetStatus("작업 공간을 먼저 닫아 주세요.");
                _workspace.ReturnToGame();
                return;
            }
            SavePlacement();
        };
        Closed += (_, _) => CancelDownloads();
#if K05_ASSETS
        Closed += (_, _) => CloseAssets();
#endif
        SizeChanged += (_, _) => OnResized();
        PositionChanged += (_, _) => TrackNormalBounds();

        // 창으로 돌아오면 프로젝트 폴더를 다시 읽는다 — 툴에서 이야기를 더했거나 저장했을 수 있다. 달라진 것이 있을 때만 다시 짓는다.
        Activated += (_, _) =>
        {
            SelectCreatedStory();
            if (_session is not null && _screen != Screen.Tools && Signature() != _signature)
            {
                Rebuild();
            }
        };
    }

    // 코드로만 지은 창이다 — Window의 테마(바탕 · 글꼴)를 그대로 받는다.
    protected override Type StyleKeyOverride => typeof(Window);

    /// <summary>지금 화면 — 시험이 본다.</summary>
    internal Screen Screen => _screen;

    /// <summary>알림 줄의 글 — 시험이 본다.</summary>
    internal string StatusText => _status.Text ?? string.Empty;

    /// <summary>화면 이동 및 사용 가이드. 시험이 누른다.</summary>
    internal CardView Nav => _nav;

    /// <summary>길잡이의 「사용 가이드」 — <c>tools.json</c>에 안내가 없으면 감춰져 있다.</summary>
    internal Button GuideButton => _guide;

    /// <summary>설정 옆의 도구 업데이트 알림.</summary>
    internal bool ToolsDotVisible => _toolsDot.IsVisible;

    /// <summary>런처 자신의 새 판을 알리는 단추의 글 — 없으면 <c>null</c>.</summary>
    internal string? SelfNoticeText => _selfNotice.IsVisible ? _selfNotice.Content as string : null;

    /// <summary>좁은 창이다 — 툴 줄의 작은 글을 숨겼다.</summary>
    internal bool IsNarrow => _narrow;

    /// <summary>그 화면으로 간다 — 일의 끝에 가는 것(연 프로젝트의 작업대 · 받으러 갈 툴의 줄). 알림 줄은 그 일이 쓴다.</summary>
    internal void Go(Screen screen)
    {
        if (screen is Screen.Settings or Screen.Tools && _screen is not (Screen.Settings or Screen.Tools))
            _settingsReturn = _screen;
        if (screen == Screen.Library && _screen is not (Screen.Studio or Screen.Library))
            _importReturn = _screen == Screen.Workbench ? Screen.Workbench : Screen.Projects;
        if (screen != Screen.Tools)
        {
            _pending = null;
            _changeResult = null;
            _confirmRemove = null;
        }
        if (screen != Screen.Templates) _catalogSelection = null;
        _confirmTemplateRemoval = null;
        if (screen is not (Screen.Projects or Screen.Templates)) _choosingTemplate = false;
        _screen = screen;
        Rebuild();
    }

    /// <summary>사람이 옮겨 가는 것(길잡이 · 「프로젝트 목록」 · Alt+←) — 이전 알림을 지운다.</summary>
    internal void Navigate(Screen screen)
    {
        _status.Text = string.Empty;
        Go(screen);
    }

    internal static LauncherSession? OpenSession(out string? problem)
    {
        try
        {
            problem = null;
            return LauncherSession.Open(AppContext.BaseDirectory, LauncherVersion());
        }
        catch (LauncherConfigException exception)
        {
            problem = exception.Message;
            return null;
        }
    }

    private static ToolVersion LauncherVersion()
        => typeof(MainWindow).Assembly.GetName().Version is { } version
            ? new ToolVersion(version.Major, version.Minor, Math.Max(version.Build, 0))
            : default;

    private Control BuildShell()
    {
        DockPanel statusRow = new();
        DockPanel.SetDock(_selfNotice, Dock.Right);
        statusRow.Children.Add(_selfNotice);
#if !K05_MODULES
        var help = Across(8);
        AddGuide(help);
        help.Children.Add(Look.Label(_session?.LauncherVersion.ToString() ?? "", Look.Caption, Look.Dim));
        DockPanel.SetDock(help, Dock.Right);
        statusRow.Children.Add(help);
#endif
        statusRow.Children.Add(new Grid { Children = { _context, _status } });

        _statusBar.Child = statusRow;

        Control nav = BuildNav();

        DockPanel shell = new();
        DockPanel.SetDock(_statusBar, Dock.Bottom);
#if K05_MODULES
        DockPanel.SetDock(nav, Dock.Left);
#else
        DockPanel.SetDock(nav, Dock.Top);
#endif
        shell.Children.Add(_statusBar);
        shell.Children.Add(nav);
#if K05_MODULES
        if (_session != null) shell.Children.Add(ProjectBar());
        if (!_companion) BuildReadingBar(shell);
#endif
        shell.Children.Add(_body);
        return shell;
    }

#if !K05_MODULES
    private Control BuildNav()
    {
        var tabs = Across(2);
        Button Tab(string label, Screen screen)
        {
            var tab = _nav.Track(label, Look.Paint(new Button
            {
                Content = label, Padding = new Thickness(16, 9), MinHeight = 42
            }, ButtonKind.Text), () => Navigate(screen));
            tab.CornerRadius = default;
            tab.BorderThickness = new Thickness(0, 0, 0, 2);
            _navButtons[label] = tab;
            return tab;
        }
        tabs.Children.Add(Tab("프로젝트", Screen.Projects));
        tabs.Children.Add(Tab("템플릿", Screen.Templates));
#if K05_ASSETS
        tabs.Children.Add(Tab("리소스", Screen.Assets));
#endif
        var settings = Tab("설정", Screen.Settings);
        var face = Across(7);
        face.Children.Add(Look.Icon(Look.ToolsIcon, Look.Soft, 16));
        face.Children.Add(new TextBlock { Text = "설정", VerticalAlignment = VerticalAlignment.Center });
        face.Children.Add(_toolsDot);
        settings.Content = face;
        Avalonia.Automation.AutomationProperties.SetName(settings, "설정");
        DockPanel.SetDock(settings, Dock.Right);
        return new Border
        {
            Padding = new Thickness(12, 0), Background = Look.Nav, BorderBrush = Look.Line,
            BorderThickness = new Thickness(0, 0, 0, 1), Child = new DockPanel { Children = { settings, tabs } },
        };
    }
#endif

    private void AddGuide(Panel panel)
    {
        if (_session?.Guide is not { } guide) return;
        _guide = _nav.Track("사용 가이드", Look.Paint(new Button
        {
            Content = "사용 가이드", FontSize = Look.Caption, Padding = new Thickness(6, 4)
        }, ButtonKind.Text), () => OpenPage(guide));
        ToolTip.SetTip(_guide, "브라우저에서 사용 가이드 열기");
        panel.Children.Add(_guide);
    }

    /// <summary>현재 화면과 설정의 업데이트 표시.</summary>
    private void PaintNav()
    {
        foreach ((string label, Button button) in _navButtons)
        {
            bool current = label switch
            {
#if K05_ASSETS
                "리소스" => _screen == Screen.Assets,
#endif
#if K05_MODULES
                "리소스" => _screen == Screen.ModuleAssets,
                "스토리" => _screen == Screen.ModuleDirector,
                "연출" => _screen == Screen.ModuleTools,
                "배포" => _screen == Screen.Distribution,
#endif
                "템플릿" => _screen == Screen.Templates,
                "설정" => _screen is Screen.Settings or Screen.Tools,
                _ => _screen is Screen.Projects or Screen.Workbench or Screen.Library or Screen.Studio,
            };
#if K05_MODULES
            PaintStudioButton(label, button, current);
#else
            button.BorderBrush = current ? Look.Accent : Look.Transparent;
            button.FontWeight = current ? FontWeight.SemiBold : FontWeight.Normal;
            Avalonia.Automation.AutomationProperties.SetItemStatus(button, current ? "현재 화면" : "");
            button.Resources["ButtonBackground"] = current ? Look.Selected : Look.Transparent;
            button.Resources["ButtonForeground"] = current ? Look.Text : Look.Soft;
#endif
        }

        PaintToolsDot();
    }

    /// <summary>지금 화면을 통째로 다시 짓는다 — 세션이 말하는 그대로.</summary>
    private void Rebuild()
    {
        ClearHandles();

        if (_session is null)
        {
            _body.Child = null;
            PaintNav();
            return;
        }

        if (_screen == Screen.Workbench && _session.Project()?.Project is null)
        {
            _screen = Screen.Projects;
        }

#if K05_ASSETS
        SyncAssetsProject();
#endif
#if K05_MODULES
        if (!ShowModule())
#endif
        _body.Child = _screen switch
        {
            Screen.Workbench => BuildWorkbench(),
#if K05_MODULES
            Screen.Distribution => BuildDistribution(),
#endif
#if K05_ASSETS
            Screen.Assets => AssetsBody(),
#endif
            Screen.Templates => BuildTemplates(),
            Screen.Settings => BuildSettings(),
            Screen.Tools => BuildTools(),
            Screen.Library => AcceptContent(BuildLibrary()),
            Screen.Studio => BuildStudio(),
            _ => BuildProjects(),
        };

#if K05_MODULES
        RefreshProjectBar();
        if (!_companion) RefreshReading();
#endif
        _signature = Signature();
        PaintNav();
        ShowUpdateNotice();
    }

    private void ShowUpdateNotice()
    {
        if (_session?.NewerLauncher is { } newer && _session.SelfPage is not null)
        {
            _selfNotice.Content = $"런처 업데이트 {newer}";
            _selfNotice.IsVisible = true;
        }
        else
        {
            _selfNotice.IsVisible = false;
        }
        ShowStatus();
    }

    internal void RefreshEditors()
    {
        if (IsVisible && _screen is Screen.Workbench or Screen.Tools or Screen.Settings) Rebuild();
    }

    private void ClearHandles()
    {
        ClearProjectHandles();
        ClearWorkbenchHandles();
        ClearToolHandles();
        _libraryRows.Clear();
    }

    /// <summary>지금 화면에 그려질 것의 지문 — 창으로 돌아왔을 때 달라진 것이 있는지 견준다.</summary>
    private string Signature()
    {
        if (_session is null)
        {
            return string.Empty;
        }

        List<string> parts = [_screen.ToString(), _session.InstalledPlayer?.ToString() ?? string.Empty];

        if (_screen == Screen.Templates || (_screen == Screen.Projects && _choosingTemplate))
            parts.AddRange(_session.TemplateList(refresh: false).Select(t => $"{t.Id}|{t.Version}|{t.Package?.Fingerprint}|{t.Problem}"));
        if (_screen == Screen.Projects)
        {
            var plan = _session.Startup();
            parts.AddRange([plan.Title, plan.Reason, _session.RecentProjects.FirstOrDefault() ?? ""]);
            parts.AddRange(_session.ProjectRows().Select(row => $"{row.Folder}|{row.Name}|{row.Problem}|{row.Player?.Line}|{row.NewerSample}|{row.Story}|{row.StoryMissing}|{row.IsPinned}|{row.LastUsed}"));
        }
        else if (_screen != Screen.Templates && _session.Project() is { } read)
        {
            parts.Add(read.Problem ?? string.Empty);

            if (read.Project is { } project)
            {
                var choice = _session.SelectedPlayer(project);
                parts.AddRange([project.Folder, project.Name, project.Player ?? string.Empty, _session.HasExternalPlayer.ToString(),
                    choice.Revision ?? string.Empty, choice.Problem ?? string.Empty]);
                parts.AddRange(project.Stories.Select(story => $"{story.Name}|{string.Join("|", story.Manuscripts)}|{story.HasDialogue}|{story.HasStaging}|{story.HasGame}"));
                parts.AddRange(project.MotionFiles);
            }
        }

        return string.Join("\n", parts);
    }

    /// <summary>본문의 틀 — 위아래로 넘치면 굴린다. 둘레는 시안의 여백(위 · 아래 32, 옆 40).</summary>
    private static ScrollViewer Page(Control content, double top = 32)
        => new()
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = new Border { Padding = new Thickness(40, top, 40, 32), Child = content },
        };

    private async void OnOpened(object? sender, EventArgs e)
    {
        if (_refreshOnOpen)
        {
            await RefreshAsync(quiet: _companion);
        }
    }

    /// <summary>알림 줄에 일의 결과를 적는다 — 다음 일이나 사람이 화면을 옮길 때까지 남는다.</summary>
    private void SetStatus(string text)
    {
        _status.Text = text;
        ShowStatus();
    }

    private void ShowStatus()
    {
#if K05_MODULES
        _statusBar.IsVisible = _selfNotice.IsVisible || !string.IsNullOrEmpty(_status.Text);
#else
        _statusBar.IsVisible = true;
        _context.IsVisible = string.IsNullOrEmpty(StatusText);
        if (_context.IsVisible)
            _context.Text = _session?.WorkspaceFolder != null && _session.Project()?.Project is { } p ? $"실행 중　{p.Name}" : "";
        _context.TextTrimming = TextTrimming.CharacterEllipsis;
#endif
    }

    // ── 창의 자리와 크기 ────────────────────────────────────────────────────

    /// <summary>지난번 닫을 때의 자리 · 크기로 — 모르면 가운데에 기본 크기로.</summary>
    private void RestorePlacement()
    {
        if (_session?.Window is not { } placement)
        {
            return;
        }

        Width = Math.Max(placement.Width, MinWidth);
        Height = Math.Max(placement.Height, MinHeight);
        Position = new PixelPoint(placement.X, placement.Y);
        WindowStartupLocation = WindowStartupLocation.Manual;
        WindowState = placement.Maximized ? WindowState.Maximized : WindowState.Normal;
        _normalPosition = Position;
        _normalSize = new Size(Width, Height);

        // 그 자리가 지금 어느 화면에도 없으면(모니터를 뗐다) 가운데로.
        Opened += (_, _) =>
        {
            if (Screens.ScreenFromPoint(new PixelPoint(placement.X + 40, placement.Y + 20)) is null && Screens.Primary is { } screen)
            {
                Position = new PixelPoint(
                    screen.WorkingArea.X + Math.Max(0, (screen.WorkingArea.Width - (int)(Width * screen.Scaling)) / 2),
                    screen.WorkingArea.Y + Math.Max(0, (screen.WorkingArea.Height - (int)(Height * screen.Scaling)) / 2));
            }
        };
    }

    // 최대화하기 전의 자리 · 크기 — 최대화한 채 닫아도 다음엔 그 크기로 돌아온다.
    private void TrackNormalBounds()
    {
        if (WindowState == WindowState.Normal)
        {
            _normalPosition = Position;
            _normalSize = ClientSize;
        }
    }

    private void SavePlacement()
    {
        TrackNormalBounds();

        if (_session is not null && _normalSize.Width > 0)
        {
            _session.RememberWindow(new WindowPlacement(
                _normalPosition.X, _normalPosition.Y, _normalSize.Width, _normalSize.Height, WindowState == WindowState.Maximized));
        }
    }

    /// <summary>창의 폭이 문턱을 넘나들면 지금 화면을 다시 짓는다 — 좁으면 툴 줄의 작은 글을 숨긴다.</summary>
    private void OnResized()
    {
        TrackNormalBounds();
#if K05_MODULES
        ArrangeNav(Bounds.Size);
#endif
        bool narrow = Bounds.Width < NarrowWidth;

        if (narrow != _narrow)
        {
            _narrow = narrow;
            Rebuild();
        }
    }
}
