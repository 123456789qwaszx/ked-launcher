using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Threading;
using Kl.Core;

namespace Kl.App;

internal sealed partial class CompanionWindow
{
    private enum Pin { Ked, Always, Off }
    private Pin _pin;
    private bool _menuOpen, _closingAll;
    private long _closeDeadline;

    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();

    private void TrackMenu(ContextMenu menu)
    {
        menu.Opened += (_, _) => _menuOpen = true;
        menu.Closed += (_, _) => _menuOpen = false;
    }

    internal ContextMenu MoreMenu { get; } = new();
    private Pin _beforeAlways = Pin.Ked;

    private void ConfigureDisplay(ContextMenu menu)
    {
        TrackMenu(menu);
        MenuItem Option(string title, Action act)
        {
            var item = new MenuItem { Header = title };
            item.Click += (_, _) => act();
            menu.Items.Add(item);
            return item;
        }
        var flip = Option("가로 / 세로 전환", Flip);
        var pin = Option("항상 위에 고정", () =>
        {
            if (_pin == Pin.Always) _pin = _beforeAlways;
            else { _beforeAlways = _pin; _pin = Pin.Always; }
        });
        pin.ToggleType = MenuItemToggleType.CheckBox;
        menu.Opened += (_, _) =>
        {
            flip.Header = _commands.Orientation == Orientation.Horizontal ? "세로로 전환" : "가로로 전환";
            pin.IsChecked = _pin == Pin.Always;
        };
        menu.Items.Add(new Separator());
        Option("설정…", () => _ = BuildToolbarSettings(WorkspaceStart.ModeFile).ShowDialog(this));
        Option("단축키…", EditKeys);
        menu.Items.Add(new Separator());
        Option("게임과 도구 함께 종료…", ConfirmExit);
        Screens.Changed += ScreensChanged;
        Closed += (_, _) => Screens.Changed -= ScreensChanged;
    }

    private void ScreensChanged(object? sender, EventArgs e) => Dispatcher.UIThread.Post(() => PositionBar(false));

    internal void Flip()
    {
        bool vertical = _commands.Orientation == Orientation.Horizontal;
        _commands.Orientation = vertical ? Orientation.Vertical : Orientation.Horizontal;
        DockPanel.SetDock(_grip, vertical ? Dock.Top : Dock.Left);
        if (_grip.Child is Avalonia.Controls.Primitives.UniformGrid dots)
        {
            dots.Columns = vertical ? 3 : 2;
            dots.Rows = vertical ? 2 : 3;
        }
        _note.MaxWidth = _save.MaxWidth = _position.MaxWidth = vertical ? 155 : 640;
        _position.TextWrapping = Avalonia.Media.TextWrapping.Wrap;
        FormatNote();
        Dispatcher.UIThread.Post(() => PositionBar(false));
    }

    internal static PixelPoint Fit(PixelRect work, PixelSize size, PixelPoint p, bool center)
    {
        int x = Math.Max(work.X, work.Right - size.Width);
        int y = Math.Max(work.Y, work.Bottom - size.Height);
        int Edge(int v, int low, int high) => v <= low + 12 ? low : v >= high - 12 ? high : v;
        return center ? new((work.X + x) / 2, Math.Min(y, work.Y + 16))
            : new(Edge(p.X, work.X, x), Edge(p.Y, work.Y, y));
    }

    private void PositionBar(bool center)
    {
        if (!IsVisible || WindowState != WindowState.Normal) return;
        var screen = Screens.ScreenFromWindow(this) ?? Screens.Primary;
        if (screen == null) return;
        var size = PixelSize.FromSize(Bounds.Size, RenderScaling);
        var fit = Fit(screen.WorkingArea, size, Position, center);
        if (Position != fit) Position = fit;
    }

    private IEnumerable<IStartedProcess> OwnedProcesses()
    {
        if (_folder != null && _session.OwnedGame(_folder) is { } game) yield return game;
        foreach (var (role, _) in WorkbenchView.Order)
            if (_session.OwnedEditor(role) is { } editor) yield return editor;
    }

    private void WatchWindows()
    {
        if (_closingAll)
        {
            if (!OwnedProcesses().Any()) { Close(); return; }
            if (Environment.TickCount64 > _closeDeadline)
            {
                _closingAll = false;
                Note("열린 창에서 저장 또는 취소를 확인하세요.");
            }
        }
        nint foreground = OperatingSystem.IsWindows() ? GetForegroundWindow() : 0;
        TrackFocus(foreground);
        bool ked = IsActive || foreground != 0 && OwnedProcesses().Any(p => p.Handle == foreground);
        Topmost = !_menuOpen && _manager?.IsActive != true && (_pin == Pin.Always || _pin == Pin.Ked && ked);
    }

    private void ConfirmExit()
    {
        var prompt = new Window { Title = "함께 종료", SizeToContent = SizeToContent.WidthAndHeight,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, CanResize = false };
        var yes = new Button { Content = "종료 요청" };
        var no = new Button { Content = "취소", IsCancel = true };
        no.Click += (_, _) => prompt.Close();
        yes.Click += (_, _) =>
        {
            prompt.Close();
            _closingAll = true;
            _closeDeadline = Environment.TickCount64 + 5000;
            foreach (var process in OwnedProcesses()) process.RequestClose();
            Note("각 창에서 저장 여부를 확인하세요.");
        };
        prompt.Content = new StackPanel { Margin = new Thickness(20), Spacing = 12, Children =
            { Look.Label("Studio에서 연 창에 종료를 요청합니다.", 14, Look.Text),
              new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Children = { no, yes } } } };
        _ = prompt.ShowDialog(this);
    }
}
