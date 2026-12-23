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
    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();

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
        nint foreground = OperatingSystem.IsWindows() ? GetForegroundWindow() : 0;
        TrackFocus(foreground);
        foreach (var (role, button) in _editors)
        {
            bool active = foreground != 0 && Child(role)?.Handle == foreground;
            var background = active ? Look.Selected : Look.Transparent;
            if (button.Resources["ButtonBackground"] == background) continue;
            button.Resources["ButtonBackground"] = background;
            button.Resources["ButtonForeground"] = active ? Look.LinkText : Look.Text;
            Avalonia.Automation.AutomationProperties.SetItemStatus(button, active ? "활성 편집기" : "");
        }
        bool ked = IsActive || foreground != 0 && OwnedProcesses().Any(p => p.Handle == foreground);
        Topmost = IsEnabled && _manager?.IsActive != true && (_pin == Pin.Always || _pin == Pin.Ked && ked);
    }
}
