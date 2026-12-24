using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.VisualTree;
using System.Text.Json;

namespace Kl.App;

internal sealed partial class CompanionWindow
{
    // Positive = Ctrl+Shift+digit, negative = Ctrl+digit. Zero leaves the command unassigned.
    private static readonly int[] Defaults = [1, 2, 3, 4, 5, 6, 7];
    private static readonly int[] Choices = [0, .. Enumerable.Range(1, 9), .. Enumerable.Range(1, 9).Select(i => -i)];
    private static string KeysFile => Path.Combine(WorkspaceStart.Local, "toolbar-keys.json");
    private int[] _keys = ReadKeys(KeysFile);
    private readonly List<(string Label, Button Button)> _targets = [];
    private readonly HashSet<Key> _down = [];
    private bool _editingKeys;

    internal static string KeyLabel(int code) => code == 0 ? "지정 안 함"
        : code > 0 ? $"Ctrl+Shift+{code}" : $"Ctrl+{-code}";

    internal static bool ValidKeys(int[]? keys) => keys is { Length: 7 } &&
        keys.All(Choices.Contains) && keys.Where(k => k != 0).Distinct().Count() == keys.Count(k => k != 0);

    internal static int[] ReadKeys(string file)
    {
        try
        {
            if (File.Exists(file) && new FileInfo(file).Length < 1024 &&
                JsonSerializer.Deserialize<int[]>(File.ReadAllText(file)) is { } keys)
            {
                // 이전 설정의 마지막 항목은 접기 전용이었다.
                if (keys.Length == 8) keys = keys[..7];
                if (ValidKeys(keys)) return keys;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { }
        return [.. Defaults];
    }

    internal static void WriteKeys(string file, int[] keys)
    {
        if (!ValidKeys(keys)) throw new ArgumentException("단축키를 확인하세요.");
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        string temp = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temp, JsonSerializer.Serialize(keys));
            File.Move(temp, file, true);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    private void BindShortcut(Button button, string label) => _targets.Add((label, button));

    private void UpdateKeyHints()
    {
        for (int i = 0; i < _targets.Count; i++)
        {
            var (label, button) = _targets[i];
            if (button == _game && button.Content is string action) label = action;
            string tip = label + " · " + KeyLabel(_keys[i]);
            if (button == _locate && !button.IsEnabled) tip += " · 스토리에서 직접 찾으세요.";
            ToolTip.SetTip(button, tip);
        }
    }

    private void ListenForKeys(Window window)
    {
        void Down(object? sender, KeyEventArgs e)
        {
            if (e.Handled || _editingKeys || !window.IsEnabled ||
                window.OwnedWindows.Any(w => w.IsVisible && w != _manager) ||
                e.Source is Visual v && (v is TextBox or ComboBox || v.FindAncestorOfType<TextBox>() != null ||
                    v.FindAncestorOfType<ComboBox>() != null)) return;
            e.Handled = InvokeShortcut(e.Key, e.KeyModifiers);
        }
        void Up(object? sender, KeyEventArgs e) => _down.Remove(e.Key);
        void Reset(object? sender, EventArgs e) => _down.Clear();
        window.AddHandler(KeyDownEvent, Down, RoutingStrategies.Tunnel);
        window.AddHandler(KeyUpEvent, Up, RoutingStrategies.Tunnel, true);
        window.Deactivated += Reset;
        Closed += (_, _) =>
        {
            window.RemoveHandler(KeyDownEvent, Down);
            window.RemoveHandler(KeyUpEvent, Up);
            window.Deactivated -= Reset;
        };
    }

    internal bool InvokeShortcut(Key key, KeyModifiers modifiers)
    {
        if (key is < Key.D1 or > Key.D9) return false;
        int digit = key - Key.D0;
        int code = modifiers switch
        {
            KeyModifiers.Control | KeyModifiers.Shift => digit,
            KeyModifiers.Control => -digit,
            _ => 0
        };
        if (code == 0 || Array.IndexOf(_keys, code) is not (>= 0 and var index)) return false;
        var button = _targets[index].Button;
        if (!button.IsEffectivelyEnabled || !IsEnabled || !IsVisible) return false;
        if (!_down.Add(key)) return true;
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        return true;
    }

    internal Window BuildKeySettings()
    {
        var dialog = new Window { Title = "도구 모음 단축키", Width = 400, Height = 500,
            MinWidth = 340, MinHeight = 300, Background = Look.Body, WindowStartupLocation = WindowStartupLocation.CenterOwner };
        var list = new StackPanel { Spacing = 6 };
        list.Children.Add(Look.Label("도구 모음과 관리 창에서 사용 · 입력 칸 제외", 13, Look.Soft));
        var choices = new List<ComboBox>();
        foreach (var (label, _) in _targets)
        {
            var box = new ComboBox { Width = 172, ItemsSource = Choices.Select(KeyLabel).ToArray(),
                SelectedIndex = Array.IndexOf(Choices, _keys[choices.Count]) };
            Avalonia.Automation.AutomationProperties.SetName(box, label);
            choices.Add(box);
            DockPanel.SetDock(box, Dock.Right);
            list.Children.Add(new DockPanel { Children = { box, Look.Label(label, 14, Look.Text) } });
        }
        var problem = Look.Label("", 13, Look.TodoText);
        var reset = new Button { Content = "기본값" };
        var cancel = new Button { Content = "취소", IsCancel = true };
        var apply = new Button { Content = "저장" };
        reset.Click += (_, _) => { for (int i = 0; i < choices.Count; i++) choices[i].SelectedIndex = Defaults[i]; };
        cancel.Click += (_, _) => dialog.Close();
        apply.Click += (_, _) =>
        {
            int[] next = choices.Select(c => c.SelectedIndex < 0 ? 0 : Choices[c.SelectedIndex]).ToArray();
            if (!ValidKeys(next)) { problem.Text = "같은 단축키가 있습니다. 중복을 해제하세요."; return; }
            try { WriteKeys(KeysFile, next); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            { problem.Text = "설정을 저장할 수 없습니다. 기존 값을 유지합니다."; return; }
            _keys = next;
            UpdateKeyHints();
            dialog.Close();
        };
        var row = new StackPanel { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right,
            Orientation = Orientation.Horizontal, Children = { reset, cancel, apply } };
        var footer = new StackPanel { Spacing = 4, Children = { problem, row } };
        DockPanel.SetDock(footer, Dock.Bottom);
        dialog.Content = new DockPanel { Margin = new Thickness(16), Children = { footer, new ScrollViewer { Content = list } } };
        return dialog;
    }

    private async void EditKeys()
    {
        if (_editingKeys) return;
        _editingKeys = true;
        var focus = FocusManager?.GetFocusedElement();
        try { await BuildKeySettings().ShowDialog(this); }
        finally
        {
            _editingKeys = false;
            if (IsVisible) focus?.Focus();
        }
    }
}
