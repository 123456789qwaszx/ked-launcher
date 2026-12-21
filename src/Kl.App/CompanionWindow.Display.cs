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
    private bool _auto, _autoFolded, _menuOpen, _closingAll;
    private long _lastHover = Environment.TickCount64;
    private long _closeDeadline;

    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();

    private void TrackMenu(ContextMenu menu)
    {
        menu.Opened += (_, _) => _menuOpen = true;
        menu.Closed += (_, _) => { _menuOpen = false; _lastHover = Environment.TickCount64; };
    }

    private void ConfigureDisplay(ContextMenu menu)
    {
        TrackMenu(menu);
        menu.Items.Add(new Separator());
        void Option(string title, Action act)
        {
            var item = new MenuItem { Header = title };
            item.Click += (_, _) => act();
            menu.Items.Add(item);
        }
        Option("도구 모음 단축키…", EditKeys);
        Option("가로 / 세로 전환", Flip);
        Option("화면 위쪽으로 이동", () => PositionBar(true));
        Option("KED 창에서만 고정", () => _pin = Pin.Ked);
        Option("항상 위에 고정", () => _pin = Pin.Always);
        Option("고정 해제", () => _pin = Pin.Off);
        Option("자동 접기 켜기 / 끄기", () => { _auto = !_auto; Note(_auto ? "자동 접기 켬" : "자동 접기 끔"); });
        menu.Items.Add(new Separator());
        Option("함께 종료…", ConfirmExit);
        PointerEntered += (_, _) =>
        {
            _lastHover = Environment.TickCount64;
            if (_autoFolded && _folded) Fold();
            _autoFolded = false;
        };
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
        if (_menuOpen || _editingKeys || IsPointerOver || IsKeyboardFocusWithin || _session.Saving || _closingAll) _lastHover = Environment.TickCount64;
        else if (_auto && !_folded && Environment.TickCount64 - _lastHover > 1800)
        {
            _autoFolded = true;
            Fold();
        }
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
