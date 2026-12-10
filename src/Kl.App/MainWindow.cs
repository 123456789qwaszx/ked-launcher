using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Kl.Core;

namespace Kl.App;

/// <summary>
/// 런처의 창 하나(docs/SPEC.md §8) — 머리(이름 · 처음이면 읽기 · 새로 고침) · 프로젝트(이야기마다 재생 · 쓰기 · 연출) · 툴 카드 · 알림 줄.
/// 화면은 <see cref="LauncherSession"/>이 말하는 프로젝트와 카드를 그리고, 누른 것을 그대로 건넨다. 일이 있을 때마다 통째로 다시 짓는다.
/// 프로젝트의 모양과 일은 <c>MainWindow.Project.cs</c>, 카드 하나의 모양은 <c>MainWindow.Cards.cs</c>, 카드를 누른 뒤의 일은 <c>MainWindow.Actions.cs</c>.
/// </summary>
public sealed partial class MainWindow : Window
{
    private static readonly IBrush WarningBrush = new SolidColorBrush(Color.Parse("#FFE0A030"));
    private static readonly IBrush CardBrush = new SolidColorBrush(Color.Parse("#14FFFFFF"));
    private static readonly IBrush LineBrush = new SolidColorBrush(Color.Parse("#33888888"));

    private readonly LauncherSession? _session;
    private readonly bool _refreshOnOpen;
    private readonly StackPanel _project = new() { Spacing = 8, Margin = new Thickness(16, 4, 16, 12) };
    private readonly TextBlock _toolsTitle = new() { Text = "툴 · 플레이어", FontSize = 13, FontWeight = FontWeight.SemiBold, Opacity = 0.8, Margin = new Thickness(16, 4, 16, 4) };
    private readonly StackPanel _cards = new() { Spacing = 10, Margin = new Thickness(16, 4, 16, 16) };
    private readonly TextBlock _status = new() { FontSize = 11, Opacity = 0.8, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
    private readonly Button _refresh = new() { Content = "새로 고침" };
    private readonly Button _guide = new() { Content = "처음이면 읽기 ↗", IsVisible = false, Margin = new Thickness(0, 0, 8, 0) };
    private readonly Button _selfNotice = new() { FontSize = 11, IsVisible = false };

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
        Width = 760;
        Height = 760;
        MinWidth = 560;
        MinHeight = 360;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Content = BuildShell();

        _refresh.Click += async (_, _) => await RefreshAsync();
        _refresh.IsEnabled = session is not null;
        _selfNotice.Click += (_, _) => OpenSelfPage();

        if (session?.Guide is { } guide)
        {
            _guide.IsVisible = true;
            _guide.Click += (_, _) => OpenPage(guide);
        }

        if (startProblem is not null)
        {
            SetStatus(startProblem);
        }
        else if (session?.WriteProblem is { } writeProblem)
        {
            SetStatus($"런처 폴더에 쓸 수 없다 — 쓸 수 있는 폴더에 풀어 주세요({writeProblem})");
        }

        Rebuild();
        Opened += OnOpened;
        Closed += (_, _) => CancelDownloads();

        // 창으로 돌아오면 프로젝트 폴더를 다시 읽는다 — 툴에서 이야기를 더했거나 저장했을 수 있다. 달라진 것이 있을 때만 다시 짓는다.
        Activated += (_, _) =>
        {
            if (_session is not null && ProjectSignature(_session.Project()) != _projectSignature)
            {
                RebuildProject();
            }
        };
    }

    // 코드로만 지은 창이다 — Window의 테마(바탕 · 글꼴)를 그대로 받는다.
    protected override Type StyleKeyOverride => typeof(Window);

    /// <summary>알림 줄의 글 — 시험이 본다.</summary>
    internal string StatusText => _status.Text ?? string.Empty;

    /// <summary>머리의 「처음이면 읽기」 — 시험이 보고 누른다. <c>tools.json</c>에 안내가 없으면 감춰져 있다.</summary>
    internal Button GuideButton => _guide;

    /// <summary>런처 자신의 새 판을 알리는 단추의 글 — 없으면 <c>null</c>.</summary>
    internal string? SelfNoticeText => _selfNotice.IsVisible ? _selfNotice.Content as string : null;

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
        TextBlock title = new() { Text = "ked 런처", FontSize = 20, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center };
        TextBlock version = new()
        {
            Text = _session is null ? string.Empty : _session.LauncherVersion.ToString(),
            FontSize = 11,
            Opacity = 0.6,
            Margin = new Thickness(8, 6, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
        };

        DockPanel header = new() { Margin = new Thickness(16, 12, 16, 8) };
        DockPanel.SetDock(_refresh, Dock.Right);
        DockPanel.SetDock(_guide, Dock.Right);
        header.Children.Add(_refresh);
        header.Children.Add(_guide);
        header.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Children = { title, version } });

        DockPanel statusRow = new();
        DockPanel.SetDock(_selfNotice, Dock.Right);
        statusRow.Children.Add(_selfNotice);
        statusRow.Children.Add(_status);

        Border statusBar = new()
        {
            Padding = new Thickness(16, 6),
            BorderThickness = new Thickness(0, 1, 0, 0),
            BorderBrush = LineBrush,
            Child = statusRow,
        };

        DockPanel shell = new();
        DockPanel.SetDock(header, Dock.Top);
        DockPanel.SetDock(statusBar, Dock.Bottom);
        shell.Children.Add(header);
        shell.Children.Add(statusBar);
        shell.Children.Add(new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = new StackPanel { Children = { _project, _toolsTitle, _cards } },
        });
        return shell;
    }

    private async void OnOpened(object? sender, EventArgs e)
    {
        if (_refreshOnOpen)
        {
            await RefreshAsync();
        }
    }

    private void SetStatus(string text) => _status.Text = text;
}
