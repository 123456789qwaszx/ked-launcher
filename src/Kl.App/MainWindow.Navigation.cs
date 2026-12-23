#if K05_MODULES
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace Kl.App;

public sealed partial class MainWindow
{
    private const double StudioHeaderHeight = 65;
    private const double FullNav = 206, SlimNav = 84;
    private const double AutoExpandWidth = 1360;
    private static readonly IBrush Gold = Look.Brush("#FFD166");
    private static readonly IBrush CurrentStep = Look.Brush("#383125");
    private readonly Border _rail = new() { Background = Look.Nav, BorderBrush = Look.Line, BorderThickness = new Thickness(0, 0, 1, 0) };
    private readonly TextBlock _brand = Look.Label("KED Studio", 19, Look.Text, FontWeight.Bold);
    private readonly TextBlock _steps = Look.Label("작업 단계", 13, Look.Dim, FontWeight.SemiBold);
    private readonly Button _fold = Look.Paint(new Button { Width = 36, Height = 36, Padding = new Thickness(8) }, ButtonKind.Text);
    private bool? _preferExpanded;
    private (bool CanExpand, bool Expanded, bool Describe, bool Short)? _navLayout;
    private readonly Grid _navCommands = new() { Margin = new Thickness(8) };

    // 폭이 바뀌어도 단추를 다시 만들지 않는다. 키보드 초점과 도구 알림 점을 그대로 둔다.
    private sealed record NavRow(StackPanel Face, TextBlock Title, TextBlock Hint, Border Marker);
    private readonly Dictionary<string, NavRow> _navRows = new(StringComparer.Ordinal);

    private readonly HashSet<Button> _stepsOnly = [];

    private Control BuildNav()
    {
        _brand.HorizontalAlignment = HorizontalAlignment.Center;
        _steps.Margin = new Thickness(14, 0, 0, 0);
        _fold.Click += (_, _) => ToggleNav();
        var head = new Border
        {
            Height = StudioHeaderHeight, Child = _brand,
            BorderBrush = Look.Line, BorderThickness = new Thickness(0, 0, 0, 1),
        };
        _navCommands.Children.Add(_steps);
        _navCommands.Children.Add(_fold);
        ToolTip.SetShowOnDisabled(_fold, true);
        var rows = new StackPanel { Spacing = 4, Margin = new Thickness(8, 0, 8, 8) };
        var utilities = new StackPanel { Spacing = 2, Margin = new Thickness(8, 4, 8, 0) };
        void Step(string label, string hint, string icon, Screen screen)
        {
            var title = Look.Label(label, 15, Look.Soft, FontWeight.SemiBold);
            var detail = Look.Label(hint, 12, Look.Dim);
            var text = new StackPanel { Spacing = 4, VerticalAlignment = VerticalAlignment.Center, Children = { title, detail } };
            var face = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { Look.Icon(icon, Look.Soft, 21), text } };
            var marker = new Border
            {
                Width = 3, Height = 28, Background = Gold, CornerRadius = new CornerRadius(2),
                VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left,
            };
            var panel = new Grid { Children = { face, marker } };
            bool utility = screen is Screen.Settings or Screen.Templates;
            if (screen == Screen.Settings)
            {
                _toolsDot.HorizontalAlignment = HorizontalAlignment.Right;
                _toolsDot.VerticalAlignment = VerticalAlignment.Top;
                _toolsDot.Margin = new Thickness(0, 7, 8, 0);
                panel.Children.Add(_toolsDot);
            }
            var button = Look.Paint(new Button
            {
                Content = panel, HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch, Padding = new Thickness(0),
            }, ButtonKind.Text);
            button.CornerRadius = new CornerRadius(9);
            AutomationProperties.SetName(button, label);
            ToolTip.SetTip(button, hint);
            _navRows.Add(label, new NavRow(face, title, detail, marker));
            _navButtons.Add(label, _nav.Track(label, button, () => Navigate(screen)));
            if (!utility) _stepsOnly.Add(button);
            (utility ? utilities : rows).Children.Add(button);
        }

        Step("게임", "현재 게임과 이야기", Look.PlayIcon, Screen.Workbench);
        Step("스토리", "이야기 쓰기", "M12 6Q8 3 2 5V19Q8 17 12 20Q16 17 22 19V5Q16 3 12 6V20", Screen.ModuleDirector);
        Step("리소스", "그림과 소리 바꾸기", Look.AssetsIcon, Screen.ModuleAssets);
        Step("연출", "장면 다듬기", "M3 10H21V20H3Z M3 10L2 6L20 2L21 6Z M8 5L11 8 M14 4L17 7", Screen.ModuleTools);
        Step("배포", "확인하고 내보내기", "M12 16V3 M7 8L12 3L17 8 M4 14V20H20V14", Screen.Distribution);
        Step("템플릿", "설치한 템플릿", Look.LibraryIcon, Screen.Templates);
        Step("설정", "도구 설치와 업데이트", Look.ToolsIcon, Screen.Settings);

        var foot = new StackPanel { Margin = new Thickness(0, 0, 0, 6) };
        foot.Children.Add(new Border { Height = 1, Background = Look.Line, Margin = new Thickness(12, 0) });
        foot.Children.Add(utilities);
        if (_session?.Guide is { } guide)
        {
            _guide = _nav.Track("사용 가이드", Look.Paint(new Button
            {
                Content = "도움말", Padding = new Thickness(8, 4), FontSize = 13, HorizontalAlignment = HorizontalAlignment.Center,
            }, ButtonKind.Text), () => OpenPage(guide));
            ToolTip.SetTip(_guide, "브라우저에서 사용 가이드 열기");
            foot.Children.Add(_guide);
        }
        var version = Look.Label(_session?.LauncherVersion.ToString() ?? "", Look.Caption, Look.Faint);
        version.HorizontalAlignment = HorizontalAlignment.Center;
        foot.Children.Add(version);
        Grid.SetRow(_navCommands, 1);
        Grid.SetRow(foot, 3);
        var scroll = new ScrollViewer { Content = rows, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        Grid.SetRow(scroll, 2);
        _rail.Child = new Grid { RowDefinitions = new("Auto,Auto,*,Auto"), Children = { head, _navCommands, scroll, foot } };
        ArrangeNav(new Size(Width, Height));
        return _rail;
    }

    // 프로젝트 목록의 방향키와 구분한다. 초점만 옮기고 실제 이동은 Enter나 Space로 한다.
    private bool MoveNavFocus(Key key)
    {
        if (FocusManager?.GetFocusedElement() is not Button focused || !_stepsOnly.Contains(focused))
            return false;

        var items = _navButtons.Values.Where(b => _stepsOnly.Contains(b) && b.IsEffectivelyEnabled).ToList();
        int index = items.IndexOf(focused);
        if (index < 0) return false;
        int target = key switch
        {
            Key.Home => 0,
            Key.End => items.Count - 1,
            Key.Up => Math.Max(index - 1, 0),
            _ => Math.Min(index + 1, items.Count - 1),
        };
        items[target].Focus(NavigationMethod.Directional);
        items[target].BringIntoView();
        return true;
    }

    private void ToggleNav()
    {
        _preferExpanded = _rail.Width == SlimNav;
        ArrangeNav(Bounds.Size);
    }

    private void ArrangeNav(Size size)
    {
        // 펼쳐도 기존 일반 배치의 최소 본문 폭을 확보한다. 좁은 동안에는 수동 선택을 보류한다.
        bool canExpand = size.Width >= NarrowWidth + FullNav - SlimNav;
        bool expanded = canExpand && (_preferExpanded ?? size.Width >= AutoExpandWidth);
        bool describe = expanded && size.Width >= AutoExpandWidth && size.Height >= 760;
        bool shortWindow = size.Height < 620;
        var layout = (canExpand, expanded, describe, shortWindow);
        if (_navLayout == layout) return;
        _navLayout = layout;
        if (!canExpand && _fold.IsFocused) _navButtons["게임"].Focus();
        _navCommands.IsVisible = canExpand || !shortWindow;
        _rail.Width = expanded ? FullNav : SlimNav;
        _brand.Text = expanded ? "KED Studio" : "KED";
        _steps.IsVisible = expanded;
        _fold.IsEnabled = canExpand;
        _fold.HorizontalAlignment = expanded ? HorizontalAlignment.Right : HorizontalAlignment.Center;
        _fold.Content = Look.Icon("M3 4H21V20H3Z M9 4V20 " + (expanded ? "M17 9L14 12L17 15" : "M14 9L17 12L14 15"), Look.Soft, 19);
        string action = expanded ? "길잡이 접기" : "길잡이 펼치기";
        AutomationProperties.SetName(_fold, action);
        ToolTip.SetTip(_fold, canExpand ? action + " (Ctrl+Shift+B)" : "창을 넓히면 길잡이를 펼칠 수 있습니다.");
        foreach ((string label, NavRow row) in _navRows)
        {
            bool step = _stepsOnly.Contains(_navButtons[label]);
            _navButtons[label].Height = shortWindow ? 42 : step && describe ? 72 : expanded ? 48 : 56;
            row.Face.Orientation = expanded ? Orientation.Horizontal : Orientation.Vertical;
            row.Face.HorizontalAlignment = expanded ? HorizontalAlignment.Left : HorizontalAlignment.Center;
            row.Face.Margin = expanded ? new Thickness(14, 0, 0, 0) : new Thickness(0);
            row.Face.Spacing = expanded ? 12 : 3;
            row.Title.FontSize = expanded ? 15 : 12;
            row.Hint.IsVisible = describe && step;
        }
    }

    private void PaintStudioButton(string label, Button button, bool current)
    {
        NavRow row = _navRows[label];
        row.Marker.IsVisible = current;
        row.Title.Foreground = current ? Gold : button.IsEnabled ? Look.Soft : Look.Faint;
        button.Resources["ButtonBackground"] = current ? CurrentStep : Look.Transparent;
        AutomationProperties.SetItemStatus(button, current ? "현재 화면" : "");
    }
}
#endif
