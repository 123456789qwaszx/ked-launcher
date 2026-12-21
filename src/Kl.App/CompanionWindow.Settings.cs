using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Kl.Core;
using static Kl.Core.WindowPlan;

namespace Kl.App;

internal sealed partial class CompanionWindow
{
    private Pin _beforeAlways = Pin.Ked;
    internal Window? SettingsWindow { get; private set; }

    private async void ShowSettings()
    {
        if (SettingsWindow != null) { SettingsWindow.Activate(); return; }
        var dialog = BuildToolbarSettings();
        SettingsWindow = dialog;
        try { await dialog.ShowDialog(this); }
        finally { SettingsWindow = null; }
    }

    internal Window BuildToolbarSettings()
    {
        var dialog = new Window
        {
            Title = "설정", Background = Look.Body, Width = 520, MaxHeight = 600,
            SizeToContent = SizeToContent.Height, CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterScreen
        };
        var body = new StackPanel { Margin = new Thickness(22, 18), Spacing = 12 };
        dialog.Content = new ScrollViewer { Content = body };
        StackPanel Row() => new() { Orientation = Orientation.Horizontal, Spacing = 8 };
        Button ActionButton(string text, Action run, ButtonKind kind = ButtonKind.Outline)
        {
            var button = Look.Paint(new Button { Content = text, MinHeight = 32, Padding = new Thickness(12, 5) }, kind);
            button.Click += (_, _) => run();
            return button;
        }
        void Leave(Action run)
        {
            dialog.Close();
            run();
        }
        body.Children.Add(Look.Label("도구 모음", 16, Look.Text, FontWeight.Bold));
        var tools = Row();
        var direction = ActionButton(_commands.Orientation == Orientation.Horizontal ? "세로로 전환" : "가로로 전환",
            () => Leave(Flip));
        var always = new CheckBox { Content = "항상 위에 고정", IsChecked = _pin == Pin.Always };
        always.IsCheckedChanged += (_, _) =>
        {
            if (always.IsChecked == true)
            {
                if (_pin != Pin.Always) _beforeAlways = _pin;
                _pin = Pin.Always;
            }
            else _pin = _beforeAlways;
        };
        tools.Children.Add(direction);
        tools.Children.Add(ActionButton("단축키…", () => Leave(EditKeys)));
        tools.Children.Add(always);
        body.Children.Add(tools);
        body.Children.Add(new Separator());
        body.Children.Add(Look.Label("작업 공간 배치", 16, Look.Text, FontWeight.Bold));

        var screens = GameAreas();
        var project = _folder == null ? null : LayoutBook.Project(_folder);
        var book = new LayoutBook();
        ReadBook(b => book = b);
        var saved = book.Presets.Keys.Order().ToArray();
        var start = project == null ? null : book.Startup.GetValueOrDefault(project);
        var picker = Look.PaintCombo(new ComboBox
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            ItemsSource = new[] { "집필 · 게임과 스토리", "연출 · 게임과 연출" }
                .Concat(saved.Select(n => "내 배치 · " + n + (n == start ? "  (시작 배치)" : ""))).ToArray(),
            SelectedIndex = start != null && Array.IndexOf(saved, start) is var index && index >= 0 ? index + 2 : 0
        });
        AutomationProperties.SetName(picker, "작업 공간");
        body.Children.Add(picker);
        var mode = Look.PaintCombo(new ComboBox
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            ItemsSource = screens.Length > 1
                ? new[] { "한 화면 · 위아래", "한 화면 · 좌우", "두 화면 · 창 분리" }
                : new[] { "한 화면 · 위아래", "한 화면 · 좌우" },
            SelectedIndex = 0
        });
        AutomationProperties.SetName(mode, "배치 방식");
        body.Children.Add(mode);
        var preview = new Border { Background = Look.Nav, CornerRadius = Look.Radius, Height = 120 };
        var hint = Look.Label("", 13, Look.Soft);
        hint.TextWrapping = TextWrapping.Wrap;
        body.Children.Add(preview);
        body.Children.Add(hint);
        string? Selected() => picker.SelectedIndex >= 2 ? saved[picker.SelectedIndex - 2] : null;
        string Role() => picker.SelectedIndex == 1 ? Stage : Write;
        var actions = Row();
        var apply = ActionButton("배치 적용", () =>
        {
            _restoreFolder = null;
            if (Selected() is { } key) Leave(() => RestorePreset(book.Presets[key]));
            else Leave(() => ArrangeTools(Role(), (LayoutMode)mode.SelectedIndex));
        }, ButtonKind.Primary);
        actions.Children.Add(apply);
        actions.Children.Add(ActionButton("현재 배치 저장…", () => Leave(() => NamePreset(null))));
        body.Children.Add(actions);
        var manage = new WrapPanel();
        void ForSaved(string label, Action<string> run)
        {
            var button = ActionButton(label, () =>
            {
                if (Selected() is { } key) Leave(() => run(key));
            }, ButtonKind.Text);
            manage.Children.Add(button);
        }
        ForSaved("현재 배치로 수정", key => ConfirmPresetChange(key, false));
        ForSaved("이름 변경…", NamePreset);
        var startup = ActionButton("", () =>
        {
            if (project == null || Selected() is not { } key) return;
            Leave(() => ReadBook(b =>
            {
                bool clear = b.Startup.GetValueOrDefault(project) == key;
                if (clear) b.Startup.Remove(project); else if (b.Presets.ContainsKey(key)) b.Startup[project] = key;
                else { Note("저장한 배치를 다시 확인하세요."); return; }
                b.Save(LayoutFile);
                Note(clear ? "시작 복원 해제" : "다음 시작 배치 · " + key);
            }));
        }, ButtonKind.Text);
        startup.IsEnabled = project != null;
        manage.Children.Add(startup);
        ForSaved("삭제…", key => ConfirmPresetChange(key, true));
        body.Children.Add(manage);
        void ShowPlan()
        {
            bool custom = Selected() != null;
            manage.IsVisible = custom;
            mode.IsVisible = !custom;
            preview.Child = null;
            preview.Padding = new Thickness(0);
            apply.IsEnabled = false;
            if (screens.Length == 0) { hint.Text = "모니터를 확인하세요."; return; }
            if (Selected() is { } key)
            {
                var preset = book.Presets[key];
                startup.Content = key == start ? "시작 복원 해제" : "시작 시 복원";
                var areas = Areas();
                if (areas.Length == 0) return;
                var windows = preset.Windows.ToDictionary(p => p.Key, p => p.Value.Resolve(p.Key, areas));
                preview.Child = LayoutPreview(windows);
                hint.Text = "저장한 창 · " + string.Join(", ", windows.Keys.Select(RoleName));
                apply.IsEnabled = _folder != null;
                if (!apply.IsEnabled) hint.Text = "게임 구성에서 작품을 먼저 선택하세요.";
                return;
            }
            var plan = Plan(Role(), (LayoutMode)mode.SelectedIndex, screens);
            if (plan.SwitchOnly)
            {
                preview.Child = Look.Label("두 창을 함께 놓을 공간이 부족합니다.", 14, Look.TodoText);
                preview.Padding = new Thickness(16);
                hint.Text = "배치 방식을 바꾸거나 화면 배율을 낮춰 주세요.";
                return;
            }
            preview.Child = LayoutPreview(plan.Windows);
            var game = plan.Windows[Game];
            var editor = plan.Windows[Role()];
            hint.Text = $"게임 {game.Width} × {game.Height}    ·    {RoleName(Role())} {editor.Width} × {editor.Height}";
            apply.IsEnabled = Child(Game) != null;
            if (!apply.IsEnabled) hint.Text = "게임을 먼저 열면 이 배치를 적용할 수 있습니다.";
        }
        picker.SelectionChanged += (_, _) => ShowPlan();
        mode.SelectionChanged += (_, _) => ShowPlan();
        ShowPlan();
        body.Children.Add(new Separator());
        var finish = ActionButton("닫기", () => dialog.Close());
        finish.IsCancel = true;
        DockPanel.SetDock(finish, Dock.Right);
        body.Children.Add(new DockPanel { Children = { finish,
            ActionButton("게임과 도구 함께 종료…", () => Leave(ConfirmExit), ButtonKind.Text) } });
        return dialog;
    }

    private static string RoleName(string role) => role switch
    {
        Game => "게임", Write => "스토리", Stage => "연출", _ => "리소스"
    };

    private static Control LayoutPreview(Dictionary<string, Frame> windows)
    {
        int left = windows.Values.Min(f => f.X), top = windows.Values.Min(f => f.Y);
        int width = windows.Values.Max(f => f.Right) - left, height = windows.Values.Max(f => f.Bottom) - top;
        double scale = Math.Min(410d / width, 100d / height);
        var canvas = new Canvas { Width = width * scale, Height = height * scale,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        foreach (var (role, f) in windows)
        {
            var label = Look.Label(RoleName(role), 12, Look.Text);
            label.HorizontalAlignment = HorizontalAlignment.Center;
            var tile = new Border
            {
                Background = Look.Brush(role == Game ? "#235385" : "#363640"),
                BorderBrush = role == Game ? Look.Accent : Look.Faint, BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(3), Width = Math.Max(1, f.Width * scale - 1),
                Height = Math.Max(1, f.Height * scale - 1), Child = label, ClipToBounds = true
            };
            Canvas.SetLeft(tile, (f.X - left) * scale);
            Canvas.SetTop(tile, (f.Y - top) * scale);
            canvas.Children.Add(tile);
        }
        return canvas;
    }
}
