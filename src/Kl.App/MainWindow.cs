using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using Kl.Core;

namespace Kl.App;

/// <summary>런처의 화면(docs/SPEC.md §8) — 길잡이의 「프로젝트」가 목록과 작업대를, 「툴」이 툴 화면을 연다.</summary>
internal enum Screen
{
    /// <summary>프로젝트 목록 — 고르고 · 만들고 · 더하는 곳.</summary>
    Projects,

    /// <summary>작업대 — 프로젝트 하나. 툴은 여기서 그 프로젝트로 연다.</summary>
    Workbench,

    Library,
    Market,
    Studio,

    /// <summary>툴 — 깔고 · 판을 고르고 · 지우는 곳.</summary>
    Tools,
}

/// <summary>
/// 런처의 창 하나(docs/SPEC.md §8) — 왼쪽 길잡이 · 본문(프로젝트 목록 · 작업대 · 창고 · 툴) · 바닥의 알림 줄.
/// 화면은 <see cref="LauncherSession"/>이 말하는 것을 그리고, 누른 것을 그대로 건넨다. 일이 있을 때마다 지금 화면을 통째로 다시 짓는다.
/// 화면마다 <c>MainWindow.Projects.cs</c> · <c>MainWindow.Workbench.cs</c> · <c>MainWindow.Tools.cs</c>, 누른 뒤의 일은 <c>MainWindow.Actions.cs</c>.
/// </summary>
public sealed partial class MainWindow : Window
{
    private readonly LauncherSession? _session;
    private readonly bool _refreshOnOpen;
    private readonly Border _body = new();
    private readonly TextBlock _status = new() { FontSize = 12, Foreground = Look.Dim, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
    private readonly Button _selfNotice = Look.Paint(new Button { FontSize = 12, IsVisible = false, Padding = new Thickness(8, 2), MinHeight = 24 }, ButtonKind.Link);
    private readonly CardView _nav = new("nav");
    private readonly Ellipse _toolsDot = Look.Dot(Look.Accent);
    private Button _guide = new() { IsVisible = false };
    private Screen _screen;
    private string _signature = string.Empty;
    private string? _message;
    private bool _narrow;
    private PixelPoint _normalPosition;
    private Size _normalSize;

    /// <summary>이보다 좁은 창에서는 툴 줄의 작은 글을 숨기고 칸을 줄인다.</summary>
    internal const double NarrowWidth = 1040;

    /// <summary>실제 창 — exe 곁의 <c>tools.json</c>으로 연다. 읽지 못하면 그 까닭만 보인다.</summary>
    public MainWindow()
        : this(OpenSession(out string? problem), problem, refreshOnOpen: true)
    {
    }

    internal MainWindow(LauncherSession? session, string? startProblem, bool refreshOnOpen)
    {
        _session = session;
        _refreshOnOpen = refreshOnOpen;

        Title = "ked 런처";
        Width = 1280;
        Height = 800;
        MinWidth = 820;
        MinHeight = 520;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = Look.Body;
        RestorePlacement();
        _narrow = Width < NarrowWidth;

        // 켜면 마지막 프로젝트의 작업대 — 읽을 수 없거나 없으면 목록.
        _screen = session?.Project()?.Project is not null ? Screen.Workbench : Screen.Projects;
        Content = BuildShell();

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
        Closing += (_, _) => SavePlacement();
        Closed += (_, _) => CancelDownloads();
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

    /// <summary>길잡이 — 「프로젝트」 · 「툴」 · 「처음이면 읽기 ↗」. 시험이 누른다.</summary>
    internal CardView Nav => _nav;

    /// <summary>길잡이의 「처음이면 읽기 ↗」 — <c>tools.json</c>에 안내가 없으면 감춰져 있다.</summary>
    internal Button GuideButton => _guide;

    /// <summary>길잡이의 「툴」에 붙은 점 — 새 판이 있거나(파랑) 깔린 툴이 하나도 없으면(주황) 선다.</summary>
    internal bool ToolsDotVisible => _toolsDot.IsVisible;

    /// <summary>런처 자신의 새 판을 알리는 단추의 글 — 없으면 <c>null</c>.</summary>
    internal string? SelfNoticeText => _selfNotice.IsVisible ? _selfNotice.Content as string : null;

    /// <summary>좁은 창이다 — 툴 줄의 작은 글을 숨겼다.</summary>
    internal bool IsNarrow => _narrow;

    /// <summary>그 화면으로 간다 — 일의 끝에 가는 것(연 프로젝트의 작업대 · 받으러 갈 툴의 줄). 알림 줄은 그 일이 쓴다.</summary>
    internal void Go(Screen screen)
    {
        if (screen != Screen.Tools)
        {
            _pending = null;
            _changeResult = null;
            _confirmRemove = null;
        }
        _screen = screen;
        Rebuild();
    }

    /// <summary>사람이 옮겨 가는 것(길잡이 · 「← 프로젝트」 · Alt+←) — 지난 일의 알림을 걷고 그 화면의 안내를 보인다.</summary>
    internal void Navigate(Screen screen)
    {
        _message = null;
        Go(screen);
    }

    private static LauncherSession? OpenSession(out string? problem)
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
        statusRow.Children.Add(_status);

        Border statusBar = new()
        {
            Height = 32,
            Padding = new Thickness(16, 0),
            Background = Look.Nav,
            BorderThickness = new Thickness(0, 1, 0, 0),
            BorderBrush = Look.Line,
            Child = statusRow,
        };

        Control nav = BuildNav();

        DockPanel shell = new();
        DockPanel.SetDock(statusBar, Dock.Bottom);
        DockPanel.SetDock(nav, Dock.Left);
        shell.Children.Add(statusBar);
        shell.Children.Add(nav);
        shell.Children.Add(_body);
        return shell;
    }

    /// <summary>왼쪽 길잡이 — 이름 · 「프로젝트」 · 「툴」, 아래에 「처음이면 읽기 ↗」와 런처의 판.</summary>
    private Control BuildNav()
    {
        StackPanel top = new() { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Center };
        top.Children.Add(new TextBlock { Text = "ked", FontSize = 18, FontWeight = FontWeight.Bold, Foreground = Look.Text, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 16) });
        top.Children.Add(NavButton("프로젝트", Look.FolderIcon, () => Navigate(Screen.Projects)));
        top.Children.Add(NavButton("마켓", "M3 10l2 -6h14l2 6v2h-18z M5 12v8h14v-8 M10 20v-5h4v5", () => Navigate(Screen.Market)));
        top.Children.Add(NavButton("창고", "M3 4h18v5H3z M5 9v11h14V9 M10 13h4", () => Navigate(Screen.Library)));
        top.Children.Add(NavButton("툴", Look.ToolsIcon, () => Navigate(Screen.Tools), _toolsDot));

        StackPanel bottom = new() { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom };

        if (_session?.Guide is { } guide)
        {
            _guide = _nav.Track("처음이면 읽기 ↗", Look.Paint(new Button
            {
                Content = new TextBlock { Text = "처음이면\n읽기 ↗", FontSize = Look.Caption, TextAlignment = TextAlignment.Center, LineHeight = 16 },
                Padding = new Thickness(6, 4),
                HorizontalAlignment = HorizontalAlignment.Center,
            }, ButtonKind.Text), () => OpenPage(guide));
            ToolTip.SetTip(_guide, "처음 쓰는 사람의 안내를 브라우저로 연다");
            bottom.Children.Add(_guide);
        }

        bottom.Children.Add(new TextBlock
        {
            Text = _session is null ? string.Empty : _session.LauncherVersion.ToString(),
            FontSize = Look.Caption,
            Foreground = Look.Faint,
            HorizontalAlignment = HorizontalAlignment.Center,
        });

        DockPanel column = new() { Margin = new Thickness(8, 16) };
        DockPanel.SetDock(bottom, Dock.Bottom);
        column.Children.Add(bottom);
        column.Children.Add(top);

        return new Border
        {
            Width = 88,
            Background = Look.Nav,
            BorderBrush = Look.Line,
            BorderThickness = new Thickness(0, 0, 1, 0),
            Child = column,
        };
    }

    private readonly Dictionary<string, Button> _navButtons = new(StringComparer.Ordinal);

    private Button NavButton(string label, string icon, Action action, Ellipse? dot = null)
    {
        Grid face = new() { Width = 72 };
        StackPanel stack = new() { Spacing = 4, HorizontalAlignment = HorizontalAlignment.Center };
        stack.Children.Add(Look.Icon(icon, Look.Soft));
        stack.Children.Add(new TextBlock { Text = label, FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center });
        face.Children.Add(stack);

        if (dot is not null)
        {
            dot.HorizontalAlignment = HorizontalAlignment.Right;
            dot.VerticalAlignment = VerticalAlignment.Top;
            dot.Margin = new Thickness(0, 0, 16, 0);
            face.Children.Add(dot);
        }

        Button button = Look.Paint(new Button { Content = face, Padding = new Thickness(0, 12) }, ButtonKind.Text);
        _navButtons[label] = button;
        return _nav.Track(label, button, action);
    }

    /// <summary>길잡이의 지금 자리와 「툴」의 점.</summary>
    private void PaintNav()
    {
        foreach ((string label, Button button) in _navButtons)
        {
            bool current = label switch
            {
                "툴" => _screen == Screen.Tools,
                "마켓" => _screen == Screen.Market,
                "창고" => _screen is Screen.Library or Screen.Studio,
                _ => _screen is Screen.Projects or Screen.Workbench,
            };
            button.Resources["ButtonBackground"] = current ? Look.Selected : Look.Transparent;
            button.Resources["ButtonForeground"] = current ? Look.Text : Look.Soft;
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

        _body.Child = _screen switch
        {
            Screen.Workbench => BuildWorkbench(),
            Screen.Tools => BuildTools(),
            Screen.Library => BuildLibrary(),
            Screen.Market => BuildMarket(),
            Screen.Studio => BuildStudio(),
            _ => BuildProjects(),
        };

        _signature = Signature();
        PaintNav();
        ShowStatus();

        if (_session.NewerLauncher is { } newer && _session.SelfPage is not null)
        {
            _selfNotice.Content = $"런처 새 판 {newer} ↗";
            _selfNotice.IsVisible = true;
        }
        else
        {
            _selfNotice.IsVisible = false;
        }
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

        if (_screen == Screen.Projects)
        {
            parts.AddRange(_session.ProjectRows().Select(row => $"{row.Folder}|{row.Name}|{row.Problem}|{row.Player?.Line}|{row.NewerSample}|{row.Story}|{row.StoryMissing}|{row.IsPinned}|{row.LastUsed}"));
        }
        else if (_session.Project() is { } read)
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
            await RefreshAsync();
        }
    }

    /// <summary>알림 줄에 일의 결과를 적는다 — 다음 일이나 사람이 화면을 옮길 때까지 남는다.</summary>
    private void SetStatus(string text)
    {
        _message = text;
        ShowStatus();
    }

    /// <summary>알림 줄 — 일의 결과가 없으면 그 화면의 안내(흐리게).</summary>
    private void ShowStatus()
    {
        _status.Text = _message ?? Hint();
        _status.Foreground = _message is null ? Look.Faint : Look.Dim;
    }

    private string Hint()
        => _session is null ? string.Empty : _screen switch
        {
            Screen.Projects => _projectRows.Count > 0
                ? $"프로젝트 {_rows.Count} · 두 번 누르거나 Enter로 연다 · Ctrl+N 새 프로젝트 · Ctrl+O 폴더 추가"
                : "Ctrl+N 새 프로젝트 · Ctrl+O 폴더 추가",
            Screen.Market => "이 PC의 무료 자료만 표시합니다 · 창작자가 입력한 이용 조건을 확인하세요.",
            Screen.Studio => "원고 한 편과 필요한 재료를 선택하세요. 창고에 있는 원본은 유지됩니다.",
            Screen.Library => "창고의 패키지는 다른 프로젝트에 복사해도 그대로 남습니다 · F5 새로 고침",
            Screen.Workbench => "Ctrl+1 ~ 4 툴 · Ctrl+5 배정 · Ctrl+R 재생 · Alt+← 프로젝트 목록",
            _ => "F5 새로 고침 · 사용 버전에서 이전 버전으로 전환할 수 있습니다",
        };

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
        bool narrow = Bounds.Width < NarrowWidth;

        if (narrow != _narrow)
        {
            _narrow = narrow;
            Rebuild();
        }
    }
}
