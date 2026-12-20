#if K05_MODULES
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Ked.Studio.Contract;

namespace Kl.App;

public sealed partial class MainWindow
{
    // 선택과 패널, 확대·이동은 모듈의 같은 본문이 유지한다. 창에서 분리될 때 잃는 위치만 기억한다.
    private sealed class Tab(Screen screen, IView<Control> view, DockPanel page, TextBlock note, string title)
    {
        public Screen Screen { get; } = screen;
        public IView<Control> View { get; } = view;
        public DockPanel Page { get; } = page;
        public TextBlock Note { get; } = note;
        public string Title { get; } = title;
        public long Revision { get; set; } = -1;
        private WeakReference<Control>? _focus;
        private readonly List<(ScrollViewer Scroll, Vector Offset)> _scrolls = [];

        public void TrackFocus() => View.Body.AddHandler(InputElement.GotFocusEvent, (_, e) =>
        {
            if (e.Source is Control control) _focus = new(control);
        }, RoutingStrategies.Bubble, handledEventsToo: true);

        public void Pause()
        {
            _scrolls.Clear();
            foreach (var scroll in Page.GetVisualDescendants().OfType<ScrollViewer>())
                if (scroll.IsEffectivelyVisible && scroll.Extent != scroll.Viewport)
                    _scrolls.Add((scroll, scroll.Offset));
            View.Deactivate();
        }

        public void Resume(Border host)
        {
            if (!View.Activate(null)) throw new InvalidOperationException("다시 열 수 없습니다.");
            host.Child = Page;
            Page.UpdateLayout();
            // 다시 그린 패널의 옛 컨트롤을 붙잡거나 뒤에 도착한 명시적 이동을 덮어쓰지 않는다.
            if (_focus != null && _focus.TryGetTarget(out var focus) && Page.IsVisualAncestorOf(focus) &&
                focus.IsEffectivelyVisible && focus.IsEffectivelyEnabled)
                focus.Focus();
            foreach (var (scroll, offset) in _scrolls)
                if (Page.IsVisualAncestorOf(scroll) && scroll.IsEffectivelyVisible) scroll.Offset = offset;
            _scrolls.Clear();
        }
    }

    // 원본 다시 열기와 합성으로 실제 화면을 버려야 할 때만 줄 ID를 잠시 맡는다.
    private readonly Dictionary<Tool, string> _lastLines = new();

    private void InvalidateTab(Tool tool)
    {
        if (!_tabs.Remove(tool, out var tab)) return;
        if (tab.View is ILinePosition { CurrentLine: { Length: > 0 } id }) _lastLines[tool] = id;
        if (_active == tab) { _active = null; _body.Child = null; }
        tab.View.Dispose();
    }

    private string? OpenUsage(Tab? source, string story, string? line)
    {
        if (source == null || source != _active || source.Screen != Screen.ModuleAssets ||
            _opened == null || _session!.Workbench() is not { } bench || _opened.Root != bench.Project.Folder ||
            _opened.Story != bench.Current?.Name) return "현재 작품과 리소스 탭을 확인하세요.";
        if (story != _opened.Story) return "작업대에서 해당 이야기를 먼저 선택하세요.";
        if (string.IsNullOrWhiteSpace(line)) return "사용처에 줄 ID가 없습니다.";
        Navigate(Screen.ModuleTools);
        if (_active?.Screen == Screen.ModuleTools && MoveModule(new Target(line))) return null;
        Navigate(Screen.ModuleAssets);
        return "연출에서 사용처를 찾지 못했습니다. 이야기와 줄 ID를 확인하세요.";
    }
}
#endif
